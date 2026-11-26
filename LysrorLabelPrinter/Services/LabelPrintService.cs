using System;
using System.Globalization;
using System.Linq;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LysrorLabelPrinter.Models;

namespace LysrorLabelPrinter.Services
{
    public class LabelPrintService
    {
        // Identical physical measurements to LabLabelPrototype.
        private const double Mm = 96.0 / 25.4;
        private const double Pt = 96.0 / 72.0;

        private const double LabelWidth = 50 * Mm;
        private const double LabelHeight = 20 * Mm;

        private const double LeftMargin = 3.5 * Mm;
        private const double RightMargin = 2.0 * Mm;
        private const double TopMargin = 1.5 * Mm;
        private const double BottomMargin = 2.5 * Mm;

        // Same starting font as the incubation project.
        private const double FontSize = 8.5 * Pt;

        // Text can shrink to fit the smaller reagent fields.
        private const double MinimumFontSize = 4.0 * Pt;

        private const int MaximumCopies = 500;

        public void PrintLabels(LysisLabel label)
        {
            if (label == null)
            {
                MessageBox.Show("Etikettinformation saknas.");
                return;
            }

            if (label.Copies < 1 ||
                label.Copies > MaximumCopies)
            {
                MessageBox.Show(
                    $"Ange mellan 1 och {MaximumCopies} etiketter.",
                    "Ogiltigt antal",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                // STEP 1: Find the installed TSC printer.
                PrintServer printServer = new LocalPrintServer();

                var tscPrinters = printServer
                    .GetPrintQueues()
                    .Where(printer =>
                        printer.Name.Contains(
                            "TSC",
                            StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (tscPrinters.Count == 0)
                {
                    MessageBox.Show(
                        "Ingen TSC-skrivare hittades.",
                        "Skrivare saknas",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                if (tscPrinters.Count > 1)
                {
                    MessageBox.Show(
                        "Flera TSC-skrivare hittades. " +
                        "Skrivarval behöver konfigureras.",
                        "Flera skrivare",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                PrintQueue printer = tscPrinters[0];

                // STEP 2: Preserve the working paper-size logic.
                PrintTicket baseTicket =
                    printer.UserPrintTicket ??
                    printer.DefaultPrintTicket ??
                    new PrintTicket();

                PrintTicket requestedTicket = baseTicket.Clone();

                var supportedSize = printer
                    .GetPrintCapabilities()
                    .PageMediaSizeCapability
                    .FirstOrDefault(IsCorrectLabelSize);

                requestedTicket.PageMediaSize =
                    supportedSize ??
                    new PageMediaSize(
                        LabelWidth, LabelHeight);

                // We create one page for every requested label,
                // so the driver must print each page only once.
                requestedTicket.CopyCount = 1;

                var validation =
                    printer.MergeAndValidatePrintTicket(
                        baseTicket,
                        requestedTicket);

                PrintTicket finalTicket =
                    validation.ValidatedPrintTicket;

                if (!IsCorrectLabelSize(
                    finalTicket.PageMediaSize))
                {
                    MessageBox.Show(
                        "Skrivardrivrutinen accepterade inte " +
                        "etikettstorleken 50 × 20 mm.\n\n" +
                        "Vald storlek: " +
                        DescribePageSize(
                            finalTicket.PageMediaSize),
                        "Fel etikettstorlek",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                if (finalTicket.CopyCount.HasValue &&
                    finalTicket.CopyCount.Value != 1)
                {
                    MessageBox.Show(
                        "Skrivardrivrutinen accepterade inte " +
                        "inställningen för en kopia per sida.",
                        "Fel kopieinställning",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                // STEP 3: Build all label pages.
                // This also checks whether the text will fit.
                FixedDocument document =
                    CreateLabelDocument(label);

                // STEP 4: Print silently.
                // No printer-selection dialog is displayed.
                PrintDialog dialog = new PrintDialog
                {
                    PrintQueue = printer,
                    PrintTicket = finalTicket
                };

                dialog.PrintDocument(
                    document.DocumentPaginator,
                    "Lysrör – Etiketter");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Etiketterna kunde inte skrivas ut.\n\n" +
                    ex.Message,
                    "Utskriftsfel",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private static FixedDocument CreateLabelDocument(
            LysisLabel label)
        {
            FixedDocument document = new FixedDocument();

            document.DocumentPaginator.PageSize =
                new Size(LabelWidth, LabelHeight);

            // Each requested copy becomes its own physical page.
            for (int i = 0; i < label.Copies; i++)
            {
                FixedPage page = CreateLabelPage(label);

                PageContent pageContent = new PageContent
                {
                    Child = page
                };

                document.Pages.Add(pageContent);
            }

            return document;
        }

        private static FixedPage CreateLabelPage(
            LysisLabel label)
        {
            FixedPage page = new FixedPage
            {
                Width = LabelWidth,
                Height = LabelHeight,
                Background = Brushes.White
            };

            double contentWidth =
                LabelWidth - LeftMargin - RightMargin;

            double contentHeight =
                LabelHeight - TopMargin - BottomMargin;

            Grid layout = new Grid
            {
                Width = contentWidth,
                Height = contentHeight
            };

            // Four rows:
            // Title, then up to three reagent rows.
            layout.RowDefinitions.Add(
                new RowDefinition
                {
                    Height = new GridLength(4.2 * Mm)
                });

            for (int i = 0; i < 3; i++)
            {
                layout.RowDefinitions.Add(
                    new RowDefinition
                    {
                        Height = new GridLength(
                            1, GridUnitType.Star)
                    });
            }

            // Two columns. The left column is wider
            // because lot numbers may contain 15–20 characters.
            layout.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(
                        62, GridUnitType.Star)
                });

            layout.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = new GridLength(
                        38, GridUnitType.Star)
                });

            double leftWidth = contentWidth * 0.62;
            double rightWidth = contentWidth * 0.38;

            double reagentRowHeight =
                (contentHeight - 4.2 * Mm) / 3.0;

            // Reserve a small gap between the columns.
            double leftTextWidth = leftWidth - 0.8 * Mm;
            double rightTextWidth = rightWidth;

            string title =
                label.Type == LysisType.Salmonella
                    ? "Salmonella lysrör"
                    : "Listeria lysrör";

            // TITLE
            TextBlock titleText = CreateFittedText(
                title,
                contentWidth,
                4.2 * Mm,
                9.0 * Pt,
                HorizontalAlignment.Center);

            Grid.SetRow(titleText, 0);
            Grid.SetColumn(titleText, 0);
            Grid.SetColumnSpan(titleText, 2);

            layout.Children.Add(titleText);

            // B: BUFFER
            AddFittedText(
                layout,
                $"B: {label.BufferLot}",
                1, 0,
                leftTextWidth,
                reagentRowHeight,
                HorizontalAlignment.Left);

            // TVD: PRODUCTION DATE
            string productionDate =
                label.ProductionDate.ToString(
                    "yyyy/MM/dd",
                    CultureInfo.InvariantCulture);

            AddFittedText(
                layout,
                $"TVD: {productionDate}",
                1, 1,
                rightTextWidth,
                reagentRowHeight,
                HorizontalAlignment.Right);

            if (label.Type == LysisType.Listeria)
            {
                // P: PROTEINASE
                AddFittedText(
                    layout,
                    $"P: {label.ProteinaseLot}",
                    2, 0,
                    leftTextWidth,
                    reagentRowHeight,
                    HorizontalAlignment.Left);

                // L: LYSOZYME
                AddFittedText(
                    layout,
                    $"L: {label.LysozymeLot}",
                    3, 0,
                    leftTextWidth,
                    reagentRowHeight,
                    HorizontalAlignment.Left);

                // PUID: BOTTOM RIGHT
                AddFittedText(
                    layout,
                    $"PUID: {label.PUID}",
                    3, 1,
                    rightTextWidth,
                    reagentRowHeight,
                    HorizontalAlignment.Right);
            }
            else
            {
                // Salmonella has no proteinase field.
                AddFittedText(
                    layout,
                    $"L: {label.LysozymeLot}",
                    2, 0,
                    leftTextWidth,
                    reagentRowHeight,
                    HorizontalAlignment.Left);

                AddFittedText(
                    layout,
                    $"PUID: {label.PUID}",
                    3, 1,
                    rightTextWidth,
                    reagentRowHeight,
                    HorizontalAlignment.Right);
            }

            // Identical placement to the incubation project.
            FixedPage.SetLeft(layout, LeftMargin);
            FixedPage.SetTop(layout, TopMargin);

            page.Children.Add(layout);

            page.Measure(
                new Size(LabelWidth, LabelHeight));

            page.Arrange(
                new Rect(
                    0, 0,
                    LabelWidth,
                    LabelHeight));

            page.UpdateLayout();

            return page;
        }

        private static void AddFittedText(
            Grid layout,
            string value,
            int row,
            int column,
            double availableWidth,
            double availableHeight,
            HorizontalAlignment alignment)
        {
            TextBlock text = CreateFittedText(
                value,
                availableWidth,
                availableHeight,
                FontSize,
                alignment);

            Grid.SetRow(text, row);
            Grid.SetColumn(text, column);

            layout.Children.Add(text);
        }

        private static TextBlock CreateFittedText(
            string value,
            double availableWidth,
            double availableHeight,
            double startingFontSize,
            HorizontalAlignment alignment)
        {
            TextBlock text = new TextBlock
            {
                Text = value ?? string.Empty,
                FontFamily = new FontFamily("Arial"),
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.None,
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Decrease the font only when the text is too large.
            for (double size = startingFontSize;
                 size >= MinimumFontSize;
                 size -= 0.25 * Pt)
            {
                text.FontSize = size;
                text.Measure(
                    new Size(
                        double.PositiveInfinity,
                        double.PositiveInfinity));

                if (text.DesiredSize.Width <= availableWidth &&
                    text.DesiredSize.Height <= availableHeight)
                {
                    return text;
                }
            }

            // Never silently cut off production information.
            throw new InvalidOperationException(
                "Texten får inte plats på etiketten: " +
                value);
        }

        private static bool IsCorrectLabelSize(
            PageMediaSize size)
        {
            if (size == null ||
                !size.Width.HasValue ||
                !size.Height.HasValue)
            {
                return false;
            }

            double tolerance = 1.0 * Mm;

            return
                Math.Abs(size.Width.Value - LabelWidth)
                    <= tolerance &&
                Math.Abs(size.Height.Value - LabelHeight)
                    <= tolerance;
        }

        private static string DescribePageSize(
            PageMediaSize size)
        {
            if (size == null ||
                !size.Width.HasValue ||
                !size.Height.HasValue)
            {
                return "Okänd";
            }

            return
                $"{size.Width.Value / Mm:0.##} × " +
                $"{size.Height.Value / Mm:0.##} mm";
        }
    }
}