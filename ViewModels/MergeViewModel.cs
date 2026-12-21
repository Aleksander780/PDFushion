using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using iText.Kernel.Pdf;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Model;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PDF_reader.ViewModels
{
    public partial class MergeViewModel : ViewModelBase
    {
        [ObservableProperty] private bool _isPreparing;
        [ObservableProperty] private bool _isMerging;
        [ObservableProperty] private bool _isPagesReady;
        [ObservableProperty] private int _progress;
        [ObservableProperty] private string _statusText = "";
        [ObservableProperty] private string _resultText = "";
        [ObservableProperty] private string _suggestedName = "merged.pdf";

        public ObservableCollection<PdfDocumentModel> SourceFiles { get; } = new();
        public ObservableCollection<MergePageViewModel> Pages { get; } = new();

        public bool IsBusy => IsPreparing || IsMerging;
        public bool CanPrepare => !IsBusy && SourceFiles.Count > 0;
        public bool CanMerge => !IsBusy && Pages.Count > 0;
        public bool CanGoBack => !IsBusy;

        public MergeViewModel()
        {
            var mainVm = PagesNavigatorSingleton.Instance.GetCurrentViewModel<MainViewModel>();
            if (mainVm != null && !string.IsNullOrEmpty(mainVm.CurrentFilePath) && File.Exists(mainVm.CurrentFilePath))
            {
                SuggestedName = $"{Path.GetFileNameWithoutExtension(mainVm.CurrentFilePath)}_merge.pdf";

                int count = GetPageCount(mainVm.CurrentFilePath);
                if (count > 0)
                {
                    SourceFiles.Add(new PdfDocumentModel(mainVm.CurrentFilePath, count) { IsDeletable = false });
                }
            }
        }

        [RelayCommand]
        private async Task AddFiles()
        {
            var window = GetMainWindow();
            if (window == null)
            {
                return;
            }

            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Выберите PDF-файлы для слияния",
                AllowMultiple = true,
                FileTypeFilter = new[] { new FilePickerFileType("PDF") { Patterns = new[] { "*.pdf" } } }
            });

            if (files.Count == 0)
            {
                return;
            }

            IsPreparing = true;
            StatusText = "Добавление файлов...";
            ResultText = "";

            try
            {
                foreach (var file in files)
                {
                    var path = file.Path.LocalPath;
                    if (SourceFiles.Any(f => f.FilePath == path))
                    {
                        continue;
                    }

                    int count = await Task.Run(() => GetPageCount(path));
                    if (count > 0)
                    {
                        SourceFiles.Add(new PdfDocumentModel(path, count) { IsDeletable = true });
                    }
                    else
                    {
                        ResultText += $"Не удалось прочитать: {Path.GetFileName(path)}\n";
                    }
                }
            }
            catch (Exception ex)
            {
                ResultText = $"Ошибка при добавлении: {ex.Message}";
            }
            finally
            {
                IsPreparing = false;
                StatusText = "";
                OnPropertyChanged(nameof(CanPrepare));
                PrepareMergeCommand.NotifyCanExecuteChanged();
            }
        }

        [RelayCommand]
        private void RemoveSourceFile(PdfDocumentModel? file)
        {
            if (file == null || !file.IsDeletable)
            {
                return;
            }

            SourceFiles.Remove(file);
            OnPropertyChanged(nameof(CanPrepare));
            PrepareMergeCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand(CanExecute = nameof(CanPrepare))]
        private async Task PrepareMerge()
        {
            ClearPages();
            IsPreparing = true;
            IsPagesReady = false;
            ResultText = "";
            Progress = 0;
            StatusText = "Подготовка...";

            try
            {
                var pagesToRender = await Task.Run(() =>
                {
                    var list = new List<(string FilePath, int PageIndex, int TotalPages)>();
                    foreach (var doc in SourceFiles)
                    {
                        for (int i = 0; i < doc.PageCount; i++)
                        {
                            list.Add((doc.FilePath, i, doc.PageCount));
                        }
                    }
                    return list;
                });

                if (pagesToRender.Count == 0)
                {
                    ResultText = "Нет страниц для отображения.";
                    return;
                }

                for (int i = 0; i < pagesToRender.Count; i++)
                {
                    var item = pagesToRender[i];

                    StatusText = $"Рендер страницы {i + 1} из {pagesToRender.Count}...";

                    var thumbnail = await Task.Run(() => RenderThumbnailDirect(item.FilePath, item.PageIndex));

                    var pageVm = new MergePageViewModel(item.FilePath, item.PageIndex + 1, item.TotalPages, i + 1)
                    {
                        Thumbnail = thumbnail
                    };

                    Pages.Add(pageVm);

                    Progress = (int)((i + 1) * 100.0 / pagesToRender.Count);
                    StatusText = $"Загрузка страниц: {i + 1} из {pagesToRender.Count}";

                    await Task.Yield();
                }

                if (Pages.Count > 0)
                {
                    IsPagesReady = true;
                    StatusText = "Страницы готовы к редактированию";
                    Progress = 100;
                }
            }
            catch (Exception ex)
            {
                ResultText = $"Ошибка при подготовке: {ex.Message}";
            }
            finally
            {
                IsPreparing = false;
            }
        }

        [RelayCommand(CanExecute = nameof(CanMerge))]
        private async Task Merge()
        {
            var window = GetMainWindow();
            if (window == null)
            {
                return;
            }

            var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Сохранить объединенный PDF",
                SuggestedFileName = SuggestedName,
                DefaultExtension = "pdf",
                FileTypeChoices = new[] { new FilePickerFileType("PDF") { Patterns = new[] { "*.pdf" } } }
            });

            if (file == null)
            {
                return;
            }

            string targetPath = file.Path.LocalPath;

            IsMerging = true;
            ResultText = "";
            Progress = 0;

            try
            {
                await Task.Run(() =>
                {
                    using var targetDoc = new PdfDocument(new PdfWriter(targetPath));

                    string? currentFilePath = null;
                    PdfDocument? currentSourceDoc = null;

                    try
                    {
                        int totalToProcess = Pages.Count;
                        int processed = 0;

                        foreach (var pageVm in Pages)
                        {
                            if (currentFilePath != pageVm.SourceFilePath)
                            {
                                if (currentSourceDoc != null)
                                {
                                    currentSourceDoc.Close();
                                }

                                currentFilePath = pageVm.SourceFilePath;
                                currentSourceDoc = new PdfDocument(new PdfReader(currentFilePath));
                            }

                            if (currentSourceDoc != null)
                            {
                                currentSourceDoc.CopyPagesTo(pageVm.PageIndexInSource, pageVm.PageIndexInSource, targetDoc);
                            }

                            processed++;

                            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                            {
                                Progress = (int)(processed * 100.0 / totalToProcess);
                                StatusText = $"Слияние: {processed} из {totalToProcess}";
                            });
                        }
                    }
                    finally
                    {
                        if (currentSourceDoc != null)
                        {
                            currentSourceDoc.Close();
                        }
                    }
                });

                ResultText = $"Успешно сохранено: {targetPath}";
                Progress = 100;
            }
            catch (Exception ex)
            {
                ResultText = $"Ошибка слияния: {ex.Message}";
            }
            finally
            {
                IsMerging = false;
            }
        }

        [RelayCommand]
        private void RemovePage(MergePageViewModel? page)
        {
            if (page == null)
            {
                return;
            }

            Pages.Remove(page);
            page.Dispose();
            UpdateIndices();

            OnPropertyChanged(nameof(CanMerge));
            MergeCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void GoBack()
        {
            PagesNavigatorSingleton.Instance.GoBack();
        }

        public void MovePage(int oldIndex, int newIndex)
        {
            if (oldIndex < 0 || oldIndex >= Pages.Count)
            {
                return;
            }

            if (newIndex < 0 || newIndex >= Pages.Count)
            {
                return;
            }

            if (oldIndex == newIndex)
            {
                return;
            }

            var item = Pages[oldIndex];
            Pages.RemoveAt(oldIndex);
            Pages.Insert(newIndex, item);
            UpdateIndices();
        }

        partial void OnIsPreparingChanged(bool value)
        {
            UpdateCommands();
        }

        partial void OnIsMergingChanged(bool value)
        {
            UpdateCommands();
        }

        private void UpdateCommands()
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(CanPrepare));
            OnPropertyChanged(nameof(CanMerge));
            OnPropertyChanged(nameof(CanGoBack));
            PrepareMergeCommand.NotifyCanExecuteChanged();
            MergeCommand.NotifyCanExecuteChanged();
            GoBackCommand.NotifyCanExecuteChanged();
        }

        private Bitmap? RenderThumbnailDirect(string filePath, int pageIndexZeroBased)
        {
            try
            {
                using var stream = File.OpenRead(filePath);
                using var skBitmap = PDFtoImage.Conversion.ToImage(
                    stream,
                    page: pageIndexZeroBased,
                    options: new PDFtoImage.RenderOptions(Dpi: 30));

                using var image = SKImage.FromBitmap(skBitmap);
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                using var ms = new MemoryStream(data.ToArray());
                return new Bitmap(ms);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void UpdateIndices()
        {
            for (int i = 0; i < Pages.Count; i++)
            {
                Pages[i].DisplayIndex = i + 1;
            }
        }

        private void ClearPages()
        {
            foreach (var p in Pages)
            {
                p.Dispose();
            }

            Pages.Clear();
            IsPagesReady = false;
        }

        private static int GetPageCount(string path)
        {
            try
            {
                using var doc = new PdfDocument(new PdfReader(path));
                return doc.GetNumberOfPages();
            }
            catch
            {
                return 0;
            }
        }

        private static Window? GetMainWindow()
        {
            return (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        }
    }
}