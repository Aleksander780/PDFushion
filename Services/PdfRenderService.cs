using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using iText.Kernel.Pdf;
using MsBox.Avalonia;
using PDF_reader.Interfaces;
using PDF_reader.Model;
using PDFtoImage;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public sealed class PdfRenderService : IService<Bitmap>, ILifeCycle
    {
        private static readonly TimeSpan ErrorDedupWindow = TimeSpan.FromSeconds(3);
        private static readonly object ErrorLock = new();
        private static readonly Dictionary<string, DateTime> LastErrorShownAt = new();
        private static bool _isErrorDialogOpen;

        public string? FilePath { get; set; }
        public int PageIndex { get; set; } = 0;
        public int MainDpi { get; set; } = 150;
        private const int ThumbnailDpi = 30;

        private static readonly Lazy<Task> PdfiumWarmup = new(WarmupPdfiumAsync, LazyThreadSafetyMode.ExecutionAndPublication);

        private readonly object _ctsLock = new();
        private CancellationTokenSource? _activeMainCts;
        private CancellationTokenSource? _activeThumbCts;

        public void StartLifeCycle()
        {
            lock (_ctsLock)
            {
                _activeMainCts = null;
                _activeThumbCts = null;
            }

            _ = PdfiumWarmup.Value;
        }

        public Task ExecutingLifeCycleAsync()
        {
            return ExecuteAsync();
        }

        public void Dispose()
        {
            CancellationTokenSource? mainCts;
            CancellationTokenSource? thumbCts;

            lock (_ctsLock)
            {
                mainCts = _activeMainCts;
                thumbCts = _activeThumbCts;
                _activeMainCts = null;
                _activeThumbCts = null;
            }

            CancelAndDispose(mainCts);
            CancelAndDispose(thumbCts);

            GC.SuppressFinalize(this);
        }

        public async Task<Bitmap?> ExecuteAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(FilePath))
                {
                    return null;
                }

                PdfDocumentModel? document = OpenDocument(FilePath);

                if (document == null)
                {
                    return null;
                }

                return await RenderMainPageAsync(document, PageIndex, rotationDegrees: 0);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка выполнения: {ex.Message}");
                return null;
            }
        }

        public PdfDocumentModel? OpenDocument(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            if (!PdfDocumentModel.IsPdfFile(path))
            {
                return null;
            }

            if (!File.Exists(path))
            {
                return null;
            }

            int pageCount = GetPageCount(path);

            if (pageCount <= 0)
            {
                return null;
            }

            return new PdfDocumentModel(path, pageCount);
        }

        public (double Width, double Height) GetPageSize(string filePath, int pageIndex)
        {
            try
            {
                using var reader = new PdfReader(filePath);
                using var doc = new PdfDocument(reader);
                var size = doc.GetPage(pageIndex + 1).GetPageSize();
                return (size.GetWidth(), size.GetHeight());
            }
            catch
            {
                return (595, 842);
            }
        }

        public int GetPageCount(string filePath)
        {
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                return Conversion.GetPageCount(stream);
            }
            catch
            {
                return 0;
            }
        }

        public List<PdfLinkModel> GetLinks(string filePath, int pageIndex)
        {
            var result = new List<PdfLinkModel>();

            try
            {
                using var reader = new PdfReader(filePath);
                using var doc = new PdfDocument(reader);

                if (pageIndex < 0 || pageIndex >= doc.GetNumberOfPages())
                {
                    return result;
                }

                var page = doc.GetPage(pageIndex + 1);

                foreach (var annot in page.GetAnnotations())
                {
                    if (!PdfName.Link.Equals(annot.GetSubtype()))
                    {
                        continue;
                    }

                    if (annot is not iText.Kernel.Pdf.Annot.PdfLinkAnnotation linkAnnot)
                    {
                        continue;
                    }

                    var rect = linkAnnot.GetRectangle();

                    if (rect == null || rect.Size() < 4)
                    {
                        continue;
                    }

                    var link = new PdfLinkModel
                    {
                        X1 = rect.GetAsNumber(0).FloatValue(),
                        Y1 = rect.GetAsNumber(1).FloatValue(),
                        X2 = rect.GetAsNumber(2).FloatValue(),
                        Y2 = rect.GetAsNumber(3).FloatValue()
                    };

                    var action = linkAnnot.GetAction();

                    if (action != null && PdfName.URI.Equals(action.Get(PdfName.S)))
                    {
                        var uri = action.GetAsString(PdfName.URI);

                        if (uri != null)
                        {
                            link.Uri = uri.ToUnicodeString();
                        }
                    }

                    if (link.Uri == null && action != null && PdfName.GoTo.Equals(action.Get(PdfName.S)))
                    {
                        var dest = action.GetAsArray(PdfName.D);

                        if (dest != null && dest.Size() > 0)
                        {
                            var destPage = dest.Get(0);

                            if (destPage is PdfNumber num)
                            {
                                link.TargetPageIndex = num.IntValue() - 1;
                            }
                            else if (destPage is PdfDictionary pageDict)
                            {
                                var pageNum = doc.GetPageNumber(pageDict);

                                if (pageNum > 0)
                                {
                                    link.TargetPageIndex = pageNum - 1;
                                }
                            }
                        }
                    }

                    if (link.Uri == null && link.TargetPageIndex == null)
                    {
                        var destObj = linkAnnot.GetDestinationObject();

                        if (destObj != null)
                        {
                            if (destObj is PdfArray destArray && destArray.Size() > 0)
                            {
                                var pageDict = destArray.GetAsDictionary(0);

                                if (pageDict != null)
                                {
                                    var pageNum = doc.GetPageNumber(pageDict);

                                    if (pageNum > 0)
                                    {
                                        link.TargetPageIndex = pageNum - 1;
                                    }
                                }
                            }
                            else if (destObj is PdfDictionary directPageDict)
                            {
                                var pageNum = doc.GetPageNumber(directPageDict);

                                if (pageNum > 0)
                                {
                                    link.TargetPageIndex = pageNum - 1;
                                }
                            }
                        }
                    }

                    result.Add(link);
                }
            }
            catch
            {
            }

            return result;
        }

        public async Task<Bitmap?> RenderMainPageAsync(
            PdfDocumentModel document,
            int pageIndex,
            int rotationDegrees = 0,
            IProgress<int>? progress = null)
        {
            if (document is null)
            {
                return null;
            }

            if (pageIndex < 0 || pageIndex >= document.PageCount)
            {
                return null;
            }

            try
            {
                CancellationTokenSource localCts = BeginNewMainRender();
                CancellationToken token = localCts.Token;

                if (progress != null)
                {
                    progress.Report(20);
                }

                try
                {
                    return await Task.Run(() =>
                    {
                        token.ThrowIfCancellationRequested();

                        using var stream = new FileStream(
                            document.FilePath,
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.Read);
                        stream.Position = 0;

                        if (progress != null)
                        {
                            progress.Report(50);
                        }

                        using var skBitmap = Conversion.ToImage(
                            stream,
                            page: pageIndex,
                            options: new RenderOptions(Dpi: MainDpi));

                        token.ThrowIfCancellationRequested();

                        if (progress != null)
                        {
                            progress.Report(65);
                        }

                        int deg = ((rotationDegrees % 360) + 360) % 360;

                        SKBitmap finalBitmap = skBitmap;
                        SKBitmap? ownedRotation = null;

                        try
                        {
                            if (deg != 0)
                            {
                                ownedRotation = RotateSkBitmap(skBitmap, deg);
                                finalBitmap = ownedRotation;
                            }

                            token.ThrowIfCancellationRequested();

                            if (progress != null)
                            {
                                progress.Report(80);
                            }

                            var result = ConvertSkiaToAvalonia(finalBitmap);

                            if (progress != null)
                            {
                                progress.Report(100);
                            }

                            return result;
                        }
                        finally
                        {
                            if (ownedRotation != null)
                            {
                                ownedRotation.Dispose();
                            }
                        }
                    }, token);
                }
                finally
                {
                    ReleaseMainRender(localCts);
                }
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Не удалось отрисовать страницу {pageIndex + 1}: {ex.Message}");
                return null;
            }
        }

        public async Task<Bitmap?[]> RenderThumbnailRangeAsync(
            PdfDocumentModel document,
            int startIndex,
            int endIndex)
        {
            if (document is null)
            {
                return Array.Empty<Bitmap?>();
            }

            if (startIndex < 0)
            {
                startIndex = 0;
            }

            if (endIndex >= document.PageCount)
            {
                endIndex = document.PageCount - 1;
            }

            if (startIndex > endIndex)
            {
                return Array.Empty<Bitmap?>();
            }

            try
            {
                CancellationTokenSource localCts = BeginNewThumbRender();
                CancellationToken token = localCts.Token;
                int count = endIndex - startIndex + 1;

                try
                {
                    return await Task.Run(() =>
                    {
                        var result = new Bitmap?[count];

                        using var stream = new FileStream(
                            document.FilePath,
                            FileMode.Open,
                            FileAccess.Read,
                            FileShare.Read);

                        for (int i = 0; i < count; i++)
                        {
                            token.ThrowIfCancellationRequested();

                            int pageIndex = startIndex + i;

                            try
                            {
                                stream.Position = 0;

                                using var skBitmap = Conversion.ToImage(
                                    stream,
                                    page: pageIndex,
                                    options: new RenderOptions(Dpi: ThumbnailDpi));

                                token.ThrowIfCancellationRequested();

                                result[i] = ConvertSkiaToAvalonia(skBitmap);
                            }
                            catch (OperationCanceledException)
                            {
                                throw;
                            }
                            catch (Exception ex)
                            {
                                _ = ShowErrorAsync($"Ошибка рендера миниатюры {pageIndex + 1}: {ex.Message}");
                                result[i] = null;
                            }
                        }

                        return result;
                    }, token);
                }
                finally
                {
                    ReleaseThumbRender(localCts);
                }
            }
            catch (OperationCanceledException)
            {
                return Array.Empty<Bitmap?>();
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка рендера миниатюр: {ex.Message}");
                return Array.Empty<Bitmap?>();
            }
        }

        private static SKBitmap RotateSkBitmap(SKBitmap source, int rotationDegrees)
        {
            int deg = ((rotationDegrees % 360) + 360) % 360;

            int w = source.Width;
            int h = source.Height;
            bool swap = deg == 90 || deg == 270;

            int newW = swap ? h : w;
            int newH = swap ? w : h;

            var rotated = new SKBitmap(newW, newH, source.ColorType, source.AlphaType);

            using var canvas = new SKCanvas(rotated);
            canvas.Clear(SKColors.Transparent);

            switch (deg)
            {
                case 90:
                    canvas.Translate(newW, 0);
                    canvas.RotateDegrees(90);
                    break;
                case 180:
                    canvas.Translate(newW, newH);
                    canvas.RotateDegrees(180);
                    break;
                case 270:
                    canvas.Translate(0, newH);
                    canvas.RotateDegrees(270);
                    break;
            }

            canvas.DrawBitmap(source, 0, 0);
            canvas.Flush();
            return rotated;
        }

        public static (float X, float Y, float W, float H) RotateRect(float x1, float y1, float x2, float y2,
            float pageW, float pageH,
            int rotationDegrees)
        {
            int deg = ((rotationDegrees % 360) + 360) % 360;

            float rx1, ry1, rx2, ry2;

            switch (deg)
            {
                case 90:
                    rx1 = pageH - y2;
                    ry1 = x1;
                    rx2 = pageH - y1;
                    ry2 = x2;
                    break;
                case 180:
                    rx1 = pageW - x2;
                    ry1 = pageH - y2;
                    rx2 = pageW - x1;
                    ry2 = pageH - y1;
                    break;
                case 270:
                    rx1 = y1;
                    ry1 = pageW - x2;
                    rx2 = y2;
                    ry2 = pageW - x1;
                    break;
                default:
                    rx1 = x1;
                    ry1 = y1;
                    rx2 = x2;
                    ry2 = y2;
                    break;
            }

            return (
                MathF.Min(rx1, rx2),
                MathF.Min(ry1, ry2),
                MathF.Abs(rx2 - rx1),
                MathF.Abs(ry2 - ry1));
        }

        public static (float X, float Y, float W, float H) LinkRectToScreen(PdfLinkModel link, float pageWidthPt,
            float pageHeightPt,
            int rotationDegrees,
            float dpi)
        {
            float scale = dpi / 72f;

            float x1 = link.X1 * scale;
            float x2 = link.X2 * scale;
            float top = (pageHeightPt - link.Y2) * scale;
            float bottom = (pageHeightPt - link.Y1) * scale;

            return RotateRect(x1, top, x2, bottom, pageWidthPt * scale, pageHeightPt * scale, rotationDegrees);
        }

        private CancellationTokenSource BeginNewMainRender()
        {
            var newCts = new CancellationTokenSource();
            CancellationTokenSource? oldCts;

            lock (_ctsLock)
            {
                oldCts = _activeMainCts;
                _activeMainCts = newCts;
            }

            CancelAndDispose(oldCts);
            return newCts;
        }

        private void ReleaseMainRender(CancellationTokenSource localCts)
        {
            lock (_ctsLock)
            {
                if (ReferenceEquals(_activeMainCts, localCts))
                {
                    _activeMainCts = null;
                }
            }

            try
            {
                localCts.Dispose();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private CancellationTokenSource BeginNewThumbRender()
        {
            var newCts = new CancellationTokenSource();
            CancellationTokenSource? oldCts;

            lock (_ctsLock)
            {
                oldCts = _activeThumbCts;
                _activeThumbCts = newCts;
            }

            CancelAndDispose(oldCts);
            return newCts;
        }

        private void ReleaseThumbRender(CancellationTokenSource localCts)
        {
            lock (_ctsLock)
            {
                if (ReferenceEquals(_activeThumbCts, localCts))
                {
                    _activeThumbCts = null;
                }
            }

            try
            {
                localCts.Dispose();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private static void CancelAndDispose(CancellationTokenSource? cts)
        {
            if (cts is null)
            {
                return;
            }

            try
            {
                cts.Cancel();
            }
            finally
            {
                cts.Dispose();
            }
        }

        private Bitmap ConvertSkiaToAvalonia(SKBitmap skBitmap)
        {
            int width = skBitmap.Width;
            int height = skBitmap.Height;

            var writeableBitmap = new WriteableBitmap(
                new Avalonia.PixelSize(width, height),
                new Avalonia.Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Premul);

            try
            {
                using (var fb = writeableBitmap.Lock())
                {
                    int copyBytes = Math.Min(width * 4, fb.RowBytes);

                    for (int y = 0; y < height; y++)
                    {
                        IntPtr srcPtr = skBitmap.GetPixels() + y * skBitmap.RowBytes;
                        IntPtr destPtr = fb.Address + y * fb.RowBytes;

                        CopyMemory(destPtr, srcPtr, copyBytes);
                    }
                }

                return writeableBitmap;
            }
            catch
            {
                writeableBitmap.Dispose();
                throw;
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", SetLastError = false)]
        private static extern void CopyMemory_Windows(IntPtr dest, IntPtr src, int count);

        [DllImport("libc", EntryPoint = "memcpy", SetLastError = false)]
        private static extern void CopyMemory_Linux(IntPtr dest, IntPtr src, IntPtr count);

        private static void CopyMemory(IntPtr dest, IntPtr src, int count)
        {
            if (count <= 0)
            {
                return;
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                CopyMemory_Windows(dest, src, count);
            }
            else
            {
                CopyMemory_Linux(dest, src, (IntPtr)count);
            }
        }

        private static async Task WarmupPdfiumAsync()
        {
            await Task.Run(() =>
            {
                try
                {
                    using var stream = new MemoryStream(MinimalPdfBytes);
                    _ = Conversion.GetPageCount(stream);
                }
                catch
                {
                }
            });
        }

        private static readonly byte[] MinimalPdfBytes = BuildMinimalPdf();

        private static byte[] BuildMinimalPdf()
        {
            const string pdf =
                "%PDF-1.4\n" +
                "1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n" +
                "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n" +
                "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>endobj\n" +
                "xref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000052 00000 n \n0000000101 00000 n \n" +
                "trailer<</Size 4/Root 1 0 R>>\nstartxref\n160\n%%EOF";

            return Encoding.ASCII.GetBytes(pdf);
        }

        private static async Task ShowErrorAsync(string message)
        {
            lock (ErrorLock)
            {
                if (_isErrorDialogOpen)
                {
                    return;
                }

                DateTime now = DateTime.UtcNow;

                if (LastErrorShownAt.TryGetValue(message, out DateTime last) && now - last < ErrorDedupWindow)
                {
                    return;
                }

                LastErrorShownAt[message] = now;
                _isErrorDialogOpen = true;
            }

            try
            {
                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await MessageBoxManager.GetMessageBoxStandard(
                        "Ошибка!",
                        message,
                        MsBox.Avalonia.Enums.ButtonEnum.Ok,
                        MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                });
            }
            finally
            {
                lock (ErrorLock)
                {
                    _isErrorDialogOpen = false;
                }
            }
        }
    }
}