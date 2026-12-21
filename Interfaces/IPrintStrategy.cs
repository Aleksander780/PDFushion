using PDF_reader.Model;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PDF_reader.Services.Printing
{
    public interface IPrintStrategy
    {
        Task<List<string>> GetPrintersAsync();
        Task<string?> GetDefaultPrinterAsync();
        Task<bool> PrintAsync(PrintSettings settings, IProgress<int>? progress = null);
        string? LastError { get; }
    }
}