using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using PDF_reader.Interfaces;
using PDF_reader.Model;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public sealed class PdfSplitService : IService<string>, ILifeCycle
    {
        private readonly object _splitLock = new();
        private bool _isInitialized;
        private bool _isDisposed;

        public string? SourceFilePath { get; set; }
        public string? TargetDirectory { get; set; }
        public IProgress<SplitProgress>? Progress { get; set; }

        public void StartLifeCycle()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(PdfSplitService));
            }

            if (_isInitialized)
            {
                return;
            }

            _ = typeof(PdfDocument);
            _isInitialized = true;
        }

        public Task ExecutingLifeCycleAsync()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(PdfSplitService));
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isInitialized = false;
            _isDisposed = true;

            SourceFilePath = null;
            TargetDirectory = null;
            Progress = null;
        }

        public async Task<string?> ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(SourceFilePath))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(TargetDirectory))
            {
                return null;
            }

            var (result, _) = await SplitPdfAsync(SourceFilePath, TargetDirectory, Progress);
            return result;
        }

        public async Task<(string? ResultPath, string? Error)> SplitPdfAsync(
            string sourcePath,
            string targetDirectory,
            IProgress<SplitProgress>? progress = null)
        {
            if (_isDisposed)
            {
                return (null, "Сервис уже освобождён");
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (!File.Exists(sourcePath))
            {
                return (null, $"Исходный файл не найден: {sourcePath}");
            }

            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                return (null, "Папка для сохранения не выбрана");
            }

            if (!Directory.Exists(targetDirectory))
            {
                return (null, $"Папка для сохранения не существует: {targetDirectory}");
            }

            return await Task.Run(() =>
            {
                lock (_splitLock)
                {
                    try
                    {
                        using var sourceDoc = new PdfDocument(new PdfReader(sourcePath));
                        int totalPages = sourceDoc.GetNumberOfPages();

                        if (totalPages <= 0)
                        {
                            return (null, "В документе нет страниц");
                        }

                        string baseName = Path.GetFileNameWithoutExtension(sourcePath);
                        string outputFolder = Path.Combine(targetDirectory, $"{baseName}_split");

                        if (Directory.Exists(outputFolder))
                        {
                            Directory.Delete(outputFolder, true);
                        }

                        Directory.CreateDirectory(outputFolder);

                        for (int pageNum = 1; pageNum <= totalPages; pageNum++)
                        {
                            string pagePath = Path.Combine(outputFolder, $"{baseName}_page_{pageNum}.pdf");

                            using (var targetDoc = new PdfDocument(new PdfWriter(pagePath)))
                            {
                                sourceDoc.CopyPagesTo(pageNum, pageNum, targetDoc);
                            }

                            if (progress != null)
                            {
                                int percent = (int)(pageNum * 100.0 / totalPages);
                                progress.Report(new SplitProgress(pageNum, totalPages, percent));
                            }
                        }

                        return (outputFolder, (string?)null);
                    }
                    catch (Exception ex)
                    {
                        return (null, $"Ошибка разбивки: {ex.Message}");
                    }
                }
            });
        }
    }
}