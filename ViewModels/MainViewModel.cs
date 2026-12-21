using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MsBox.Avalonia;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Model;
using PDF_reader.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PDF_reader.ViewModels
{
    public partial class MainViewModel : ViewModelBase
    {
        private const float PANORAMA_RATIO = 100f;
        private const float PANORAMA_RATIO_MIN = 0.1f;
        private const float PANORAMA_RATIO_MAX = 5f;
        private const float PANORAMA_ZOOM_DELTA_PLUS = 0.1f;
        private const float PANORAMA_ZOOM_DELTA_MINUS = -0.1f;

        private static readonly TimeSpan ErrorDedupWindow = TimeSpan.FromSeconds(3);
        private static readonly object ErrorLock = new();
        private static readonly Dictionary<string, DateTime> LastErrorShownAt = new();
        private static bool _isErrorDialogOpen;

        private readonly Dictionary<int, int> _pageRotations = new();
        private readonly ConcurrentQueue<PageThumbnailViewModel> _renderQueue = new();
        private bool _isQueueProcessing;

        private PdfDocumentModel? _document;
        private int _currentRotation;

        [ObservableProperty] private bool _isDropZoneVisible = true;
        [ObservableProperty] private bool _isPdfLoaded;
        [ObservableProperty] private bool _isLoading;
        [ObservableProperty] private Bitmap? _currentPageImage;
        [ObservableProperty] private int _loadingProgress;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        private int _totalPages;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        private int _currentPageIndex;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ZoomText))]
        private double _zoomLevel = 1.0;

        [ObservableProperty] private string? _currentFilePath;

        [ObservableProperty] private List<PdfLinkModel> _currentPageLinks = new();
        [ObservableProperty] private double _currentPageWidthPt = 595;
        [ObservableProperty] private double _currentPageHeightPt = 842;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CurrentPagePlainText))]
        private PdfPageTextModel _currentPageText = PdfPageTextModel.Empty();

        public ObservableCollection<PageThumbnailViewModel> PageThumbnails { get; } = new();

        public int CurrentRotation
        {
            get => _currentRotation;
            private set
            {
                if (_currentRotation == value)
                {
                    return;
                }
                _currentRotation = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasRotation));
            }
        }

        public bool HasRotation => _currentRotation != 0;
        public string ZoomText => $"{(int)(ZoomLevel * 100)}%";
        public string PageInfo => TotalPages > 0 ? $"{CurrentPageIndex + 1} / {TotalPages}" : string.Empty;
        public string CurrentPagePlainText => _currentPageText.ToPlainText();

        [RelayCommand]
        private void OpenCompressWindow()
        {
            var vm = new CompressViewModel();
            if (!string.IsNullOrEmpty(CurrentFilePath))
            {
                _ = vm.LoadSourceFileAsync(CurrentFilePath);
            }
            PagesNavigatorSingleton.Instance.NavigateTo(vm);
        }

        [RelayCommand]
        private void OpenSplitWindow()
        {
            var vm = new SplitFileViewModel();
            if (!string.IsNullOrEmpty(CurrentFilePath))
            {
                vm.LoadSourceFile(CurrentFilePath);
            }
            PagesNavigatorSingleton.Instance.NavigateTo(vm);
        }

        [RelayCommand]
        private void OpenMergeWindow()
        {
            var vm = new MergeViewModel();
            if (!string.IsNullOrEmpty(CurrentFilePath))
            {
                vm.SuggestedName = $"{Path.GetFileNameWithoutExtension(CurrentFilePath)}_merge.pdf";
            }
            PagesNavigatorSingleton.Instance.NavigateTo(vm);
        }

        [RelayCommand]
        private void OpenPrintWindow()
        {
            if (string.IsNullOrEmpty(CurrentFilePath) || !File.Exists(CurrentFilePath) || _document == null)
            {
                return;
            }

            PagesNavigatorSingleton.Instance.NavigateTo(new PrintViewModel(_document));
        }

        [RelayCommand]
        private void OpenSettingsWindow()
        {
            PagesNavigatorSingleton.Instance.NavigateTo(new SettingsViewModel());
        }

        [RelayCommand]
        private void OpenAboutWindow()
        {
            PagesNavigatorSingleton.Instance.NavigateTo(new AboutViewModel());
        }

        [RelayCommand]
        private async Task OpenFileButtonClicked()
        {
            if (IsLoading)
            {
                return;
            }

            var loadService = ServiceLocatorSingleton.Instance.GetService<LoadingFileService>();
            string? path = await loadService.ExecuteAsync();

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            await OpenPdfAsync(path);
        }

        [RelayCommand]
        private async Task SetPasswordToCurrentFile()
        {
            if (string.IsNullOrEmpty(CurrentFilePath) || !File.Exists(CurrentFilePath))
            {
                await ShowErrorAsync("Файл не выбран.");
                return;
            }

            var dialogService = ServiceLocatorSingleton.Instance.GetService<SetPasswordDialogService>();
            var encryptService = ServiceLocatorSingleton.Instance.GetService<PdfEncryptService>();

            string suggested = $"{Path.GetFileNameWithoutExtension(CurrentFilePath)}_protected.pdf";

            var (password, outputPath) = await dialogService.RequestNewPasswordAndPathAsync(CurrentFilePath, suggested);

            if (password is null || outputPath is null)
            {
                return;
            }

            IsLoading = true;
            try
            {
                string? savedPath = await Task.Run(() => encryptService.EncryptToFile(CurrentFilePath, password, outputPath));

                if (savedPath is null || !File.Exists(savedPath))
                {
                    await ShowErrorAsync("Не удалось установить пароль (файл не создан).");
                    return;
                }

                CurrentFilePath = savedPath;
                await OpenPdfAsync(savedPath);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task NextPage()
        {
            if (IsLoading || _document == null || CurrentPageIndex >= TotalPages - 1)
            {
                return;
            }

            CurrentPageIndex++;
            await LoadPage(CurrentPageIndex);
        }

        [RelayCommand]
        private async Task PreviousPage()
        {
            if (IsLoading || _document == null || CurrentPageIndex <= 0)
            {
                return;
            }

            CurrentPageIndex--;
            await LoadPage(CurrentPageIndex);
        }

        [RelayCommand]
        private async Task SelectPage(PageThumbnailViewModel? page)
        {
            if (IsLoading || page == null || _document == null || CurrentPageIndex == page.Index)
            {
                return;
            }

            CurrentPageIndex = page.Index;
            await LoadPage(page.Index);
        }

        [RelayCommand]
        private void SetZoom(string zoomStr)
        {
            if (double.TryParse(zoomStr.Replace("%", ""), out double percent))
            {
                ZoomLevel = Math.Clamp(percent / PANORAMA_RATIO, PANORAMA_RATIO_MIN, PANORAMA_RATIO_MAX);
            }
        }

        [RelayCommand]
        private void ZoomIn() => ZoomByDelta(PANORAMA_ZOOM_DELTA_PLUS);

        [RelayCommand]
        private void ZoomOut() => ZoomByDelta(PANORAMA_ZOOM_DELTA_MINUS);

        public void ZoomByDelta(double delta)
        {
            ZoomLevel = Math.Clamp(ZoomLevel + delta, PANORAMA_RATIO_MIN, PANORAMA_RATIO_MAX);
        }

        [RelayCommand]
        private async Task RotateClockwise()
        {
            if (_document == null || IsLoading)
            {
                return;
            }

            int newDeg = (GetRotation(CurrentPageIndex) + 90) % 360;
            SetRotation(CurrentPageIndex, newDeg);
            CurrentRotation = newDeg;

            await ReloadCurrentPageAsync();
        }

        [RelayCommand]
        private async Task RotateCounterClockwise()
        {
            if (_document == null || IsLoading)
            {
                return;
            }

            int newDeg = (GetRotation(CurrentPageIndex) + 270) % 360;
            SetRotation(CurrentPageIndex, newDeg);
            CurrentRotation = newDeg;

            await ReloadCurrentPageAsync();
        }

        [RelayCommand]
        private async Task ResetRotation()
        {
            if (_document == null || IsLoading || CurrentRotation == 0)
            {
                return;
            }

            SetRotation(CurrentPageIndex, 0);
            CurrentRotation = 0;

            await ReloadCurrentPageAsync();
        }

        public async Task OpenPdfAsync(string path)
        {
            if (IsLoading || string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (!PdfDocumentModel.IsPdfFile(path))
            {
                await ShowErrorAsync("Файл не является PDF.");
                return;
            }

            if (PdfAssociationService.IsSamplePdf(path))
            {
                return;
            }

            try
            {
                var passwordService = ServiceLocatorSingleton.Instance.GetService<PdfPasswordService>();

                if (passwordService.IsEncrypted(path))
                {
                    var dialogService = ServiceLocatorSingleton.Instance.GetService<SetPasswordDialogService>();

                    string? password = await dialogService.RequestPasswordForOpenAsync(path);
                    if (string.IsNullOrEmpty(password))
                    {
                        return;
                    }

                    string? decrypted = await Task.Run(() => passwordService.DecryptToTemp(path, password));

                    if (string.IsNullOrEmpty(decrypted) || !File.Exists(decrypted))
                    {
                        await ShowErrorAsync("Не удалось расшифровать PDF. Проверьте пароль.");
                        return;
                    }

                    await LoadPdfAsync(decrypted);
                    return;
                }

                await LoadPdfAsync(path);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка при открытии PDF: {ex.Message}");
            }
        }

        public async Task OpenFileFromCommandLineAsync(string path)
        {
            if (IsLoading || string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (!PdfDocumentModel.IsPdfFile(path))
            {
                return;
            }

            if (PdfAssociationService.IsSamplePdf(path))
            {
                return;
            }

            await OpenPdfAsync(path);
        }

        public async Task OpenFileFromDropAsync(string path)
        {
            if (IsLoading || string.IsNullOrWhiteSpace(path) || !PdfDocumentModel.IsPdfFile(path))
            {
                return;
            }

            var loadService = ServiceLocatorSingleton.Instance.GetService<LoadingFileService>();
            string? processedPath = await loadService.ProcessSelectedFileAsync(path);

            if (string.IsNullOrWhiteSpace(processedPath))
            {
                return;
            }

            await OpenPdfAsync(processedPath);
        }

        public async Task GoToPageAsync(int pageIndex)
        {
            if (_document == null || pageIndex < 0 || pageIndex >= TotalPages)
            {
                return;
            }

            CurrentPageIndex = pageIndex;
            await LoadPage(pageIndex);
        }

        public void QueueThumbnailRender(PageThumbnailViewModel thumb)
        {
            if (_document == null || thumb.IsRendered || thumb.Image != null)
            {
                return;
            }

            thumb.IsRendered = true;
            _renderQueue.Enqueue(thumb);

            if (!_isQueueProcessing)
            {
                _isQueueProcessing = true;
                _ = ProcessQueueAsync();
            }
        }

        public void UnloadThumbnail(PageThumbnailViewModel thumb)
        {
            if (thumb.Image == null)
            {
                return;
            }

            thumb.Image = null;
            thumb.IsRendered = false;
        }

        private async Task ReloadCurrentPageAsync()
        {
            if (_document == null)
            {
                return;
            }

            IsLoading = true;
            LoadingProgress = 0;

            try
            {
                CurrentPageImage = null;

                var renderService = ServiceLocatorSingleton.Instance.GetService<PdfRenderService>();
                var progress = new Progress<int>(p => LoadingProgress = p);

                int deg = GetRotation(CurrentPageIndex);
                CurrentRotation = deg;

                Bitmap? bitmap = await renderService.RenderMainPageAsync(
                    _document, CurrentPageIndex, rotationDegrees: deg, progress: progress);

                if (bitmap != null)
                {
                    CurrentPageImage = bitmap;
                    CurrentPageLinks = renderService.GetLinks(_document.FilePath, CurrentPageIndex);

                    var textService = ServiceLocatorSingleton.Instance.GetService<WordListenerService>();
                    CurrentPageText = textService.GetPageText(_document.FilePath, CurrentPageIndex);
                }
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Не удалось повернуть страницу: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task ProcessQueueAsync()
        {
            var renderService = ServiceLocatorSingleton.Instance.GetService<PdfRenderService>();

            try
            {
                while (_renderQueue.TryDequeue(out var thumb))
                {
                    if (_document == null)
                    {
                        break;
                    }

                    try
                    {
                        Bitmap[]? bitmaps = await renderService.RenderThumbnailRangeAsync(_document, thumb.Index, thumb.Index);

                        if (bitmaps.Length > 0 && bitmaps[0] != null)
                        {
                            thumb.Image = bitmaps[0];
                        }
                        else
                        {
                            thumb.IsRendered = false;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        thumb.IsRendered = false;
                    }
                    catch (Exception)
                    {
                        thumb.IsRendered = false;
                    }
                }
            }
            finally
            {
                _isQueueProcessing = false;
            }
        }

        private async Task LoadPdfAsync(string path)
        {
            IsLoading = true;
            LoadingProgress = 0;

            try
            {
                _renderQueue.Clear();
                _document = null;

                foreach (var thumb in PageThumbnails)
                {
                    thumb.Dispose();
                }

                PageThumbnails.Clear();
                CurrentPageImage = null;

                _pageRotations.Clear();
                CurrentRotation = 0;
                CurrentPageLinks = new List<PdfLinkModel>();
                CurrentPageText = PdfPageTextModel.Empty();

                var renderService = ServiceLocatorSingleton.Instance.GetService<PdfRenderService>();
                PdfDocumentModel? document = renderService.OpenDocument(path);

                if (document == null || !document.HasPages)
                {
                    IsDropZoneVisible = true;
                    IsPdfLoaded = false;
                    await ShowErrorAsync($"Не удалось открыть PDF-файл:\n{path}");
                    return;
                }

                _document = document;
                CurrentFilePath = path;
                TotalPages = document.PageCount;

                for (int i = 0; i < TotalPages; i++)
                {
                    PageThumbnails.Add(new PageThumbnailViewModel(i));
                }

                var (w, h) = renderService.GetPageSize(path, 0);
                CurrentPageWidthPt = w;
                CurrentPageHeightPt = h;

                var mainProgress = new Progress<int>(p => LoadingProgress = p);
                Bitmap? mainBitmap = await renderService.RenderMainPageAsync(
                    document, 0, rotationDegrees: 0, progress: mainProgress);

                if (mainBitmap == null)
                {
                    IsDropZoneVisible = true;
                    IsPdfLoaded = false;
                    _document = null;
                    CurrentFilePath = null;
                    await ShowErrorAsync("Не удалось отрисовать первую страницу PDF.");
                    return;
                }

                CurrentPageImage = mainBitmap;
                CurrentPageIndex = 0;
                ZoomLevel = 1.0;
                IsDropZoneVisible = false;
                IsPdfLoaded = true;

                CurrentPageLinks = renderService.GetLinks(path, 0);

                var textService = ServiceLocatorSingleton.Instance.GetService<WordListenerService>();
                CurrentPageText = textService.GetPageText(path, 0);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка при загрузке PDF: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
                LoadingProgress = 100;
            }
        }

        private async Task LoadPage(int pageIndex)
        {
            if (_document == null)
            {
                return;
            }

            IsLoading = true;
            LoadingProgress = 0;

            try
            {
                CurrentPageImage = null;

                var renderService = ServiceLocatorSingleton.Instance.GetService<PdfRenderService>();
                var progress = new Progress<int>(p => LoadingProgress = p);

                int deg = GetRotation(pageIndex);
                CurrentRotation = deg;

                Bitmap? bitmap = await renderService.RenderMainPageAsync(
                    _document, pageIndex, rotationDegrees: deg, progress: progress);

                if (bitmap != null)
                {
                    CurrentPageImage = bitmap;

                    string path = _document.FilePath;
                    var (w, h) = renderService.GetPageSize(path, pageIndex);
                    CurrentPageWidthPt = w;
                    CurrentPageHeightPt = h;

                    CurrentPageLinks = renderService.GetLinks(path, pageIndex);

                    var textService = ServiceLocatorSingleton.Instance.GetService<WordListenerService>();
                    CurrentPageText = textService.GetPageText(path, pageIndex);
                }
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Не удалось отрисовать страницу {pageIndex + 1}: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private int GetRotation(int pageIndex) => _pageRotations.TryGetValue(pageIndex, out var r) ? r : 0;

        private void SetRotation(int pageIndex, int degrees) => _pageRotations[pageIndex] = ((degrees % 360) + 360) % 360;

        private static async Task ShowErrorAsync(string message)
        {
            lock (ErrorLock)
            {
                if (_isErrorDialogOpen)
                {
                    return;
                }

                DateTime now = DateTime.UtcNow;
                if (LastErrorShownAt.TryGetValue(message, out DateTime last) &&
                    now - last < ErrorDedupWindow)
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

        partial void OnCurrentPageImageChanged(Bitmap? oldValue, Bitmap? newValue)
        {
            if (ReferenceEquals(oldValue, newValue) || oldValue == null)
            {
                return;
            }

            try
            {
                oldValue.Dispose();
            }
            catch (ObjectDisposedException)
            {
                // ignore
            }
        }
    }
}