using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public sealed class PdfPageTextModel
    {
        public bool HasText { get; }
        public IReadOnlyList<PdfTextLine> Lines { get; }

        public PdfPageTextModel(bool hasText, IReadOnlyList<PdfTextLine> lines)
        {
            HasText = hasText;
            Lines = lines;
        }

        public static PdfPageTextModel Empty()
        {
            return new PdfPageTextModel(false, new List<PdfTextLine>());
        }

        public string ToPlainText()
        {
            if (Lines.Count == 0)
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder();

            for (int i = 0; i < Lines.Count; i++)
            {
                var line = Lines[i];

                for (int j = 0; j < line.Words.Count; j++)
                {
                    sb.Append(line.Words[j].Text);

                    if (j < line.Words.Count - 1)
                    {
                        sb.Append(' ');
                    }
                }

                if (i < Lines.Count - 1)
                {
                    sb.Append('\n');
                }
            }

            return sb.ToString();
        }
    }
}
