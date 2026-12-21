using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public enum PdfPageKind
    {
        Empty = 0,
        Text = 1,
        Image = 2,
        Mixed = 3
    }

    public sealed class PdfTextWord
    {
        public string Text { get; }
        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }

        public PdfTextWord(string text, double x, double y, double width, double height)
        {
            Text = text;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}
