namespace PDF_reader.Model
{
    public class PdfLinkModel
    {
        public float X1 { get; set; }
        public float Y1 { get; set; }
        public float X2 { get; set; }
        public float Y2 { get; set; }

        public string? Uri { get; set; }

        public int? TargetPageIndex { get; set; }
    }
}