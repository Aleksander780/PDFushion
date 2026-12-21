using System;
using System.Collections.Generic;
using System.Text;

namespace PDF_reader.Model
{
    public enum PrintRangeMode
    {
        AllPages,
        SinglePage
    }

    public enum DuplexMode
    {
        OneSided,
        TwoSidedLongEdge
    }

    public class PrintSettings
    {
        public string FilePath { get; set; } = string.Empty;
        public int PageCount { get; set; }

        public PrintRangeMode RangeMode { get; set; } = PrintRangeMode.AllPages;
        public int SinglePageIndex { get; set; }

        public DuplexMode Duplex { get; set; } = DuplexMode.OneSided;

        public string? PrinterName { get; set; }
        public int Dpi { get; set; } = 150;
        public int Copies { get; set; } = 1;

        public void Normalize()
        {
            if (Dpi <= 0)
            {
                Dpi = 150;
            }

            if (Dpi > 600)
            {
                Dpi = 600;
            }

            if (Copies < 1)
            {
                Copies = 1;
            }

            if (Copies > 99)
            {
                Copies = 99;
            }

            if (PageCount < 0)
            {
                PageCount = 0;
            }

            if (SinglePageIndex < 0)
            {
                SinglePageIndex = 0;
            }

            if (PageCount > 0 && SinglePageIndex >= PageCount)
            {
                SinglePageIndex = PageCount - 1;
            }
        }
    }
}