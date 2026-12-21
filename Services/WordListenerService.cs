using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using PDF_reader.Interfaces;
using PDF_reader.Model;
using System;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public sealed class WordListenerService : IService<PdfPageTextModel>, ILifeCycle
    {
        private bool _isInitialized;
        private bool _isDisposed;

        public string? FilePath { get; set; }
        public int PageIndex { get; set; }

        public void StartLifeCycle()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(WordListenerService));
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
                throw new ObjectDisposedException(nameof(WordListenerService));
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
            FilePath = null;
            PageIndex = 0;
        }

        public Task<PdfPageTextModel> ExecuteAsync()
        {
            if (string.IsNullOrWhiteSpace(FilePath))
            {
                return Task.FromResult(PdfPageTextModel.Empty());
            }

            return Task.FromResult(GetPageText(FilePath, PageIndex));
        }

        public PdfPageTextModel GetPageText(string filePath, int pageIndex)
        {
            if (_isDisposed)
            {
                return PdfPageTextModel.Empty();
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (string.IsNullOrWhiteSpace(filePath))
            {
                return PdfPageTextModel.Empty();
            }

            try
            {
                using var reader = new PdfReader(filePath);
                using var doc = new PdfDocument(reader);

                if (pageIndex < 0 || pageIndex >= doc.GetNumberOfPages())
                {
                    return PdfPageTextModel.Empty();
                }

                var page = doc.GetPage(pageIndex + 1);
                var listener = new WordListener();
                PdfTextExtractor.GetTextFromPage(page, listener);
                listener.FlushLine();

                if (listener.Lines.Count == 0)
                {
                    return PdfPageTextModel.Empty();
                }

                return new PdfPageTextModel(true, listener.Lines);
            }
            catch
            {
                return PdfPageTextModel.Empty();
            }
        }

        public bool HasText(string filePath, int pageIndex)
        {
            if (_isDisposed)
            {
                return false;
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (string.IsNullOrWhiteSpace(filePath))
            {
                return false;
            }

            try
            {
                using var reader = new PdfReader(filePath);
                using var doc = new PdfDocument(reader);

                if (pageIndex < 0 || pageIndex >= doc.GetNumberOfPages())
                {
                    return false;
                }

                var page = doc.GetPage(pageIndex + 1);
                var strategy = new SimpleTextExtractionStrategy();
                string text = PdfTextExtractor.GetTextFromPage(page, strategy);
                return !string.IsNullOrWhiteSpace(text);
            }
            catch
            {
                return false;
            }
        }

        public PdfPageKind GetPageKind(string filePath, int pageIndex)
        {
            if (_isDisposed)
            {
                return PdfPageKind.Empty;
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (string.IsNullOrWhiteSpace(filePath))
            {
                return PdfPageKind.Empty;
            }

            bool hasText = HasText(filePath, pageIndex);
            bool hasImage = HasImage(filePath, pageIndex);

            if (hasText && hasImage)
            {
                return PdfPageKind.Mixed;
            }

            if (hasText)
            {
                return PdfPageKind.Text;
            }

            if (hasImage)
            {
                return PdfPageKind.Image;
            }

            return PdfPageKind.Empty;
        }

        private static bool HasImage(string filePath, int pageIndex)
        {
            try
            {
                using var reader = new PdfReader(filePath);
                using var doc = new PdfDocument(reader);

                if (pageIndex < 0 || pageIndex >= doc.GetNumberOfPages())
                {
                    return false;
                }

                var page = doc.GetPage(pageIndex + 1);
                var resources = page.GetResources();

                if (resources == null)
                {
                    return false;
                }

                PdfDictionary? xObjects = resources.GetResource(PdfName.XObject);

                if (xObjects == null)
                {
                    return false;
                }

                foreach (var key in xObjects.KeySet())
                {
                    PdfDictionary? streamDict = xObjects.GetAsDictionary(key);

                    if (streamDict == null)
                    {
                        continue;
                    }

                    var subtype = streamDict.GetAsName(PdfName.Subtype);

                    if (PdfName.Image.Equals(subtype))
                    {
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}