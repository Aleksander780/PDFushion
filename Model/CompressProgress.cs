using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public record CompressProgress(int Attempt, int MaxAttempts, int Dpi,
        int JpegQuality,
        int CurrentPage,
        int TotalPages,
        int PagePercent);
}
