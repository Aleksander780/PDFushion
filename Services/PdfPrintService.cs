using PDF_reader.Interfaces;
using PDF_reader.Model;
using PDF_reader.Services.Printing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PdfPrintService : IService<bool>, ILifeCycle
    {
        private IPrintStrategy? _strategy;

        public string? LastError => _strategy?.LastError;

        public void StartLifeCycle()
        {
            _strategy = true switch
            {
                _ when OperatingSystem.IsWindows() => new WindowsPrintStrategy(),
                _ when OperatingSystem.IsLinux() => new UnixPrintStrategy(),
                _ when OperatingSystem.IsMacOS() => new UnixPrintStrategy(),
                _ => new UnixPrintStrategy()
            };
        }

        public Task ExecutingLifeCycleAsync()
        {
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _strategy = null;
            GC.SuppressFinalize(this);
        }

        public Task<bool> ExecuteAsync()
        {
            return Task.FromResult(false);
        }

        public Task<List<string>> GetInstalledPrintersAsync()
        {
            if (_strategy == null)
            {
                return Task.FromResult(new List<string>());
            }

            return _strategy.GetPrintersAsync();
        }

        public Task<string?> GetDefaultPrinterAsync()
        {
            if (_strategy == null)
            {
                return Task.FromResult<string?>(null);
            }

            return _strategy.GetDefaultPrinterAsync();
        }

        public async Task<bool> PrintAsync(PrintSettings settings, IProgress<int>? progress = null)
        {
            if (_strategy == null)
            {
                return false;
            }

            if (settings == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(settings.FilePath) || !File.Exists(settings.FilePath))
            {
                return false;
            }

            settings.Normalize();

            if (settings.PageCount <= 0)
            {
                return false;
            }

            return await _strategy.PrintAsync(settings, progress);
        }
    }
}