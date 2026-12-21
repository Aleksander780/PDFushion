using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public sealed class PdfTextLine
    {
        public IReadOnlyList<PdfTextWord> Words { get; }

        public PdfTextLine(IReadOnlyList<PdfTextWord> words)
        {
            Words = words;
        }
    }
}
