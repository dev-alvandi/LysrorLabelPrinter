using System;
using System.Collections.Generic;
using System.Text;

using System;

namespace LysrorLabelPrinter.Models
{
    public class LysisLabel
    {
        public LysisType Type { get; set; }

        public string BufferLot { get; set; } = "";

        public string ProteinaseLot { get; set; } = "";

        public string LysozymeLot { get; set; } = "";

        public DateTime ProductionDate { get; set; }
            = DateTime.Today;

        public string PUID { get; set; } = "";

        public int Copies { get; set; } = 1;
    }
}