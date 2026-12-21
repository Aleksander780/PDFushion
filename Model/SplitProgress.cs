using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Model
{
    public record SplitProgress(int CurrentPage, int TotalPages, int Percent);
}