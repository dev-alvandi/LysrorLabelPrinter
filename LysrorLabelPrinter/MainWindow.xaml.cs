
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LysrorLabelPrinter.Models;
using LysrorLabelPrinter.Services;

namespace LysrorLabelPrinter
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            // Default production date
            ProductionDatePicker.SelectedDate = DateTime.Today;

            // Register events
            LysisTypeComboBox.SelectionChanged += LysisTypeChanged;
            PrintButton.Click += PrintButton_Click;

            // Position the calendar popup on the right
            ProductionDatePicker.Loaded += (_, _) =>
            {
                ProductionDatePicker.ApplyTemplate();

                if (ProductionDatePicker.Template.FindName(
                    "PART_Popup", ProductionDatePicker) is Popup popup)
                {
                    popup.PlacementTarget = ProductionDatePicker;
                    popup.Placement = PlacementMode.Custom;

                    popup.CustomPopupPlacementCallback =
                        (popupSize, targetSize, offset) =>
                        new[]
                        {
                            new CustomPopupPlacement(
                                new Point(
                                    targetSize.Width - popupSize.Width,
                                    targetSize.Height),
                                PopupPrimaryAxis.Horizontal)
                        };
                }
            };
        }

        // Clear lot numbers when changing lysis type
        private void LysisTypeChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            BufferTextBox.Clear();
            ProteinaseTextBox.Clear();
            LysozymeTextBox.Clear();
        }

        // Handle the print button
        private void PrintButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Validate number of labels
            if (!int.TryParse(CopiesTextBox.Text, out int copies)
                || copies <= 0)
            {
                MessageBox.Show(
                    "Ange ett giltigt antal etiketter.",
                    "Ogiltigt antal",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Ensure a production date is selected
            if (ProductionDatePicker.SelectedDate == null)
            {
                MessageBox.Show(
                    "Välj ett tillverkningsdatum.",
                    "Datum saknas",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Determine lysis type
            LysisType selectedType =
                LysisTypeComboBox.SelectedIndex == 0
                    ? LysisType.Salmonella
                    : LysisType.Listeria;

            // Create the label object
            LysisLabel label = new LysisLabel
            {
                Type = selectedType,

                BufferLot = BufferTextBox.Text,

                ProteinaseLot =
                    selectedType == LysisType.Listeria
                        ? ProteinaseTextBox.Text
                        : "",

                LysozymeLot = LysozymeTextBox.Text,

                ProductionDate =
                    ProductionDatePicker.SelectedDate.Value,

                PUID = PuidTextBox.Text,

                Copies = copies
            };

            // Send the labels to the TSC printer
            LabelPrintService printService =
                new LabelPrintService();

            printService.PrintLabels(label);
        }
    }
}