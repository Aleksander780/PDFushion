using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using iText.IO.Image;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using PDF_reader.Interfaces;
using PDF_reader.Model;
using PDFtoImage;
using SkiaSharp;
using System;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PdfCompressService : IService<string>, ILifeCycle
    {
        private Window? _window;
        private readonly object _compressLock = new();

        public string? SourceFilePath { get; set; }
        public string? TargetFilePath { get; set; }
        public int Quality { get; set; } = 75;
        public bool UseGrayscale { get; set; } = false;

        public void StartLifeCycle() => _window = ResolveWindow();
        public Task ExecutingLifeCycleAsync() => ExecuteAsync();

        public void Dispose()
        {
            _window = null;
            SourceFilePath = null;
            TargetFilePath = null;
        }

        public async Task<string?> ExecuteAsync()
        {
            if (string.IsNullOrEmpty(SourceFilePath) || string.IsNullOrEmpty(TargetFilePath))
            {
                return null;
            }

            var (result, _) = await CompressWithErrorAsync(SourceFilePath, TargetFilePath, Quality, UseGrayscale, progress: null);

            return result;
        }

        public async Task<string?> PickTargetFileAsync(string suggestedName)
        {
            Window? window = _window;
            if (window == null)
            {
                return null;
            }

            IStorageFile? file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Куда сохранить сжатый PDF",
                SuggestedFileName = suggestedName,
                DefaultExtension = "pdf",
                FileTypeChoices = new[] { new FilePickerFileType("PDF") { Patterns = new[] { "*.pdf" } } }
            });

            return file?.Path.LocalPath;
        }

        public async Task<long> EstimateSizeAsync(string sourcePath, int quality, bool grayscale)
        {
            if (!File.Exists(sourcePath))
            {
                return 0;
            }

            quality = Math.Clamp(quality, 0, 100);
            int targetDpi = MapQualityToDpi(quality);
            int jpegQuality = MapQualityToJpeg(quality);

            return await Task.Run(() =>
            {
                try
                {
                    long originalSize = new FileInfo(sourcePath).Length;
                    long textBytes = 0;
                    long estimatedScanBytes = 0;

                    // 1. Первый проход: только определяем, какие страницы текстовые, какие — сканы. PdfReader открыт, но не держим одновременно все страницы.
                    int totalPages;
                    System.Collections.Generic.List<int> scanIndices = new();

                    using (var reader = new PdfReader(sourcePath))
                    using (var pdfDoc = new PdfDocument(reader))
                    {
                        totalPages = pdfDoc.GetNumberOfPages();

                        for (int i = 1; i <= totalPages; i++)
                        {
                            var page = pdfDoc.GetPage(i);
                            if (PageHasText(page))
                                textBytes += originalSize / totalPages;
                            else
                                scanIndices.Add(i - 1);
                        }
                    }

                    // 2. Пробный рендер 1–3 сканов. Каждый рендер — свой PdfReader, чтобы не держать документ целиком.
                    int probeCount = Math.Min(3, scanIndices.Count);
                    long probeBytes = 0;

                    for (int k = 0; k < probeCount; k++)
                    {
                        int index = scanIndices[k * scanIndices.Count / Math.Max(1, probeCount)];
                        probeBytes += RenderPageToJpegSize(sourcePath, index, targetDpi, jpegQuality, grayscale);
                    }

                    if (probeCount > 0)
                    {
                        double avgPerScan = (double)probeBytes / probeCount;
                        estimatedScanBytes = (long)(avgPerScan * scanIndices.Count);
                    }

                    long total = textBytes + estimatedScanBytes;
                    return (long)(total * 1.10);
                }
                catch
                {
                    return 0;
                }
            });
        }

        public async Task<(string? ResultPath, string? Error)> CompressWithErrorAsync(string sourcePath, string targetPath, int quality, bool grayscale, IProgress<CompressProgress>? progress)
        {
            if (!File.Exists(sourcePath))
            {
                return (null, $"Исходный файл не найден: {sourcePath}");
            }

            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return (null, "Не указан путь для сохранения");
            }

            quality = Math.Clamp(quality, 0, 100);

            return await Task.Run(() =>
            {
                lock (_compressLock)
                {
                    try
                    {
                        long originalSize = new FileInfo(sourcePath).Length;

                        int currentDpi = MapQualityToDpi(quality);
                        int currentJpegQuality = MapQualityToJpeg(quality);
                        const int maxAttempts = 5;

                        for (int attempt = 1; attempt <= maxAttempts; attempt++)
                        {
                            if (File.Exists(targetPath)) File.Delete(targetPath);

                            CreateCompressedPdf(sourcePath, targetPath, currentDpi, currentJpegQuality, grayscale, attempt, maxAttempts, progress);

                            long newSize = new FileInfo(targetPath).Length;

                            if (newSize < originalSize)
                            {
                                return (targetPath, (string?)null);
                            }

                            currentDpi = Math.Max(72, currentDpi - 30);
                            currentJpegQuality = Math.Max(30, currentJpegQuality - 15);
                        }

                        if (File.Exists(targetPath)) File.Delete(targetPath);

                        return (null, "Не удалось сжать файл до размера меньше оригинала. Возможно, он уже оптимизирован.");
                    }
                    catch (Exception ex)
                    {
                        if (File.Exists(targetPath))
                        {
                            File.Delete(targetPath);
                        }

                        return (null, $"{ex.GetType().Name}: {ex.Message}");
                    }
                }
            });
        }

        private static void CreateCompressedPdf(string sourcePath, string targetPath, int targetDpi, int jpegQuality, bool grayscale, int attempt, int maxAttempts, IProgress<CompressProgress>? progress)
        {
            int totalPages;

            using (var countDoc = new PdfDocument(new PdfReader(sourcePath)))
            {
                totalPages = countDoc.GetNumberOfPages();
            }

            using var targetDoc = new PdfDocument(new PdfWriter(targetPath));

            for (int i = 1; i <= totalPages; i++)
            {
                using (var sourceDoc = new PdfDocument(new PdfReader(sourcePath)))
                {
                    var sourcePage = sourceDoc.GetPage(i);
                    bool hasText = PageHasText(sourcePage);

                    if (hasText)
                    {
                        sourceDoc.CopyPagesTo(i, i, targetDoc);
                    }
                    else
                    {
                        Rectangle rect = sourcePage.GetPageSize();
                        AddScanPage(targetDoc, sourcePath, i - 1, rect,
                                    targetDpi, jpegQuality, grayscale);
                    }
                }

                int percent = (int)(i * 100.0 / totalPages);
                progress?.Report(new CompressProgress(
                    attempt, maxAttempts, targetDpi, jpegQuality,
                    i, totalPages, percent));
            }
        }

        private static void AddScanPage(PdfDocument targetDoc, string sourcePath, int pageIndexZeroBased, Rectangle originalRect,
            int targetDpi,
            int jpegQuality,
            bool grayscale)
        {
            byte[] jpegBytes;

            using (var stream = File.OpenRead(sourcePath))
            {
                using var skBitmap = Conversion.ToImage(stream, page: pageIndexZeroBased, options: new RenderOptions(Dpi: targetDpi));

                SKBitmap sourceForEncode = skBitmap;
                SKBitmap? grayBitmap = null;

                try
                {
                    if (grayscale)
                    {
                        grayBitmap = new SKBitmap(new SKImageInfo(skBitmap.Width, skBitmap.Height,
                            SKColorType.Gray8, SKAlphaType.Opaque));
                        skBitmap.CopyTo(grayBitmap, SKColorType.Gray8);
                        sourceForEncode = grayBitmap;
                    }

                    using var image = SKImage.FromBitmap(sourceForEncode);
                    using var data = image.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
                    jpegBytes = data.ToArray();
                }
                finally
                {
                    grayBitmap?.Dispose();
                }
            }

            var pageSize = new PageSize(originalRect.GetWidth(), originalRect.GetHeight());
            var newPage = targetDoc.AddNewPage(pageSize);

            var imageData = ImageDataFactory.Create(jpegBytes);
            var canvas = new PdfCanvas(newPage);

            canvas.AddImageFittedIntoRectangle(imageData, originalRect, false);
        }

        private static bool PageHasText(PdfPage page)
        {
            try
            {
                var strategy = new LocationTextExtractionStrategy();
                string text = PdfTextExtractor.GetTextFromPage(page, strategy);
                return !string.IsNullOrWhiteSpace(text);
            }
            catch
            {
                return false;
            }
        }

        private static long RenderPageToJpegSize(string sourcePath, int pageIndexZeroBased, int dpi, int jpegQuality, bool grayscale)
        {
            try
            {
                using var stream = File.OpenRead(sourcePath);
                using var skBitmap = Conversion.ToImage(
                    stream,
                    page: pageIndexZeroBased,
                    options: new RenderOptions(Dpi: dpi));

                SKBitmap sourceForEncode = skBitmap;
                SKBitmap? grayBitmap = null;

                try
                {
                    if (grayscale)
                    {
                        grayBitmap = new SKBitmap(new SKImageInfo(
                            skBitmap.Width, skBitmap.Height,
                            SKColorType.Gray8, SKAlphaType.Opaque));
                        skBitmap.CopyTo(grayBitmap, SKColorType.Gray8);
                        sourceForEncode = grayBitmap;
                    }

                    using var image = SKImage.FromBitmap(sourceForEncode);
                    using var data = image.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
                    return data?.Size ?? 0;
                }
                finally
                {
                    grayBitmap?.Dispose();
                }
            }
            catch
            {
                return 0;
            }
        }

        private static int MapQualityToJpeg(int quality)
        {
            return (int)Math.Round(30 + (90 - 30) * (Math.Clamp(quality, 0, 100) / 100.0));
        }

        private static int MapQualityToDpi(int quality)
        {
            return (int)Math.Round(72 + (300 - 72) * (Math.Clamp(quality, 0, 100) / 100.0));
        }

        private static Window? ResolveWindow() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
    }
}