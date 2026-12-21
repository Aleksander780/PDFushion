using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Model;
using PDF_reader.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.ViewModels
{
    public partial class SplitFileViewModel : ViewModelBase
    {
        [ObservableProperty] private string _sourceFilePath = string.Empty;
        [ObservableProperty] private string _sourceFileName = "Файл не выбран";
        [ObservableProperty] private string _sourceSizeText = "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(TargetFolderName))]
        [NotifyPropertyChangedFor(nameof(HasTargetFolder))]
        [NotifyCanExecuteChangedFor(nameof(StartSplittingCommand))]
        private string _targetDirectory = string.Empty;

        [ObservableProperty] private int _pageCount = 0;
        [ObservableProperty] private string _pagesCountText = "";

        [ObservableProperty] private bool _isSplitting = false;
        [ObservableProperty] private int _progress = 0;
        [ObservableProperty] private string _resultText = "";
        [ObservableProperty] private string _stageText = "";

        public bool HasSourceFile => !string.IsNullOrEmpty(SourceFilePath);
        public bool HasTargetFolder => !string.IsNullOrEmpty(TargetDirectory);

        public string TargetFolderName => string.IsNullOrEmpty(TargetDirectory) ? "Папка не выбрана" : TargetDirectory;

        public bool CanStart => HasSourceFile && HasTargetFolder && !IsSplitting && PageCount > 0;
        public bool CanGoBack => !IsSplitting;

        partial void OnSourceFilePathChanged(string value)
        {
            OnPropertyChanged(nameof(HasSourceFile));
            StartSplittingCommand.NotifyCanExecuteChanged();
        }

        partial void OnPageCountChanged(int value)
        {
            PagesCountText = value > 0 ? $"Будет создано: {value} шт." : "";
            StartSplittingCommand.NotifyCanExecuteChanged();
        }

        partial void OnIsSplittingChanged(bool value)
        {
            OnPropertyChanged(nameof(CanGoBack));
            StartSplittingCommand.NotifyCanExecuteChanged();
        }

        public void LoadSourceFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return;
            }

            SourceFilePath = path;
            SourceFileName = Path.GetFileName(path);
            var info = new FileInfo(path);
            SourceSizeText = $"{info.Length / 1024.0 / 1024.0:F2} МБ";

            try
            {
                var renderService = ServiceLocatorSingleton.Instance.GetService<PdfRenderService>();
                PageCount = renderService.GetPageCount(path);
            }
            catch
            {
                PageCount = 0;
            }

            TargetDirectory = info.DirectoryName ?? "";
        }

        [RelayCommand]
        private async Task PickTargetFolder()
        {
            var window = Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;

            if (window == null)
            {
                return;
            }

            var folders = await window.StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
            {
                Title = "Выберите папку для сохранения",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                TargetDirectory = folders[0].Path.LocalPath;
            }
        }

        [RelayCommand]
        private void GoBack()
        {
            if (IsSplitting)
            {
                return;
            }
            PagesNavigatorSingleton.Instance.GoBack();
        }

        [RelayCommand(CanExecute = nameof(CanStart))]
        private async Task StartSplitting()
        {
            IsSplitting = true;
            Progress = 0;
            ResultText = "";
            StageText = "Подготовка...";

            try
            {
                PdfSplitService service = ServiceLocatorSingleton.Instance.GetService<PdfSplitService>();

                Progress<SplitProgress> progressReporter = new Progress<SplitProgress>(p =>
                {
                    Progress = p.Percent;
                    StageText = $"Обработка страницы {p.CurrentPage} из {p.TotalPages}";
                });

                var (resultPath, error) = await service.SplitPdfAsync(SourceFilePath, TargetDirectory, progressReporter);

                if (resultPath != null)
                {
                    ResultText = $"Готово! Файлы сохранены в папку:\n{resultPath}";
                }
                else
                {
                    ResultText = error ?? "Неизвестная ошибка";
                }
            }
            finally
            {
                IsSplitting = false;
                Progress = 100;
                StageText = "";
            }
        }
    }
}