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
    public partial class CompressViewModel : ViewModelBase
    {
        [ObservableProperty] private string _sourceFilePath = string.Empty;
        [ObservableProperty] private string _sourceFileName = "Файл не выбран";
        [ObservableProperty] private string _sourceSizeText = "";
        [ObservableProperty] private string _targetFilePath = string.Empty;
        [ObservableProperty] private string _targetFileName = "Путь не выбран";

        [ObservableProperty] private string _estimatedSizeText = "";
        [ObservableProperty] private bool _isEstimatedSizeBigger = false;
        [ObservableProperty] private int _quality = 100;
        [ObservableProperty] private bool _useGrayscale = false;
        [ObservableProperty] private bool _isCompressing = false;
        [ObservableProperty] private int _progress = 0;
        [ObservableProperty] private string _resultText = "";
        [ObservableProperty] private string _stageText = "";

        public bool HasSourceFile => !string.IsNullOrEmpty(SourceFilePath);
        public bool HasTargetFile => !string.IsNullOrEmpty(TargetFilePath);
        public bool CanStart => HasSourceFile && HasTargetFile && !IsCompressing;
        public bool CanGoBack => !IsCompressing;

        private int _estimateVersion = 0;
        private long _sourceFileBytes = 0;

        partial void OnSourceFilePathChanged(string value) => OnPropertyChanged(nameof(HasSourceFile));

        partial void OnTargetFilePathChanged(string value) => OnPropertyChanged(nameof(HasTargetFile));

        partial void OnIsCompressingChanged(bool value)
        {
            OnPropertyChanged(nameof(CanStart));
            OnPropertyChanged(nameof(CanGoBack));
        }

        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void GoBack()
        {
            PagesNavigatorSingleton.Instance.GoBack();
        }

        public async Task LoadSourceFileAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return;
            }

            SourceFilePath = path;
            SourceFileName = Path.GetFileName(path);

            var info = new FileInfo(path);
            _sourceFileBytes = info.Length;
            SourceSizeText = $"{info.Length / 1024.0 / 1024.0:F2} МБ";

            var dir = Path.GetDirectoryName(path);
            var name = Path.GetFileNameWithoutExtension(path);
            TargetFilePath = Path.Combine(dir ?? "", $"{name}_compressed.pdf");
            TargetFileName = Path.GetFileName(TargetFilePath);

            OnPropertyChanged(nameof(HasSourceFile));
            OnPropertyChanged(nameof(HasTargetFile));

            await UpdateEstimateAsync();
        }

        [RelayCommand]
        private async Task PickTargetFile()
        {
            PdfCompressService service = ServiceLocatorSingleton.Instance.GetService<PdfCompressService>();

            string suggested = HasSourceFile
                ? $"{Path.GetFileNameWithoutExtension(SourceFileName)}_compressed.pdf"
                : "compressed.pdf";

            string? path = await service.PickTargetFileAsync(suggested);
            if (path == null)
            {
                return;
            }

            TargetFilePath = path;
            TargetFileName = Path.GetFileName(path);
            OnPropertyChanged(nameof(HasTargetFile));
        }

        partial void OnQualityChanged(int value)
        {
            if (!HasSourceFile)
            {
                return;
            }

            _ = UpdateEstimateAsync();
        }

        partial void OnUseGrayscaleChanged(bool value)
        {
            if (!HasSourceFile)
            {
                return;
            }

            _ = UpdateEstimateAsync();
        }

        private async Task UpdateEstimateAsync()
        {
            if (!HasSourceFile)
            {
                return;
            }

            int myVersion = ++_estimateVersion;

            await Task.Delay(500);
            if (myVersion != _estimateVersion)
            {
                return;
            }

            PdfCompressService service = ServiceLocatorSingleton.Instance.GetService<PdfCompressService>();

            long bytes = await service.EstimateSizeAsync(SourceFilePath, Quality, UseGrayscale);

            if (myVersion != _estimateVersion)
            {
                return;
            }

            if (bytes > 0)
            {
                EstimatedSizeText = $"~{bytes / 1024.0 / 1024.0:F2} МБ";
                IsEstimatedSizeBigger = bytes > _sourceFileBytes;
            }
            else
            {
                EstimatedSizeText = "—";
                IsEstimatedSizeBigger = false;
            }
        }

        [RelayCommand(CanExecute = nameof(CanStart))]
        private async Task StartCompression()
        {
            IsCompressing = true;
            Progress = 0;
            ResultText = "";
            StageText = "Подготовка...";

            bool success = false;

            try
            {
                PdfCompressService service = ServiceLocatorSingleton.Instance.GetService<PdfCompressService>();

                Progress<CompressProgress> progressReporter = new Progress<CompressProgress>(p =>
                {
                    Progress = p.PagePercent;

                    string attemptText = p.MaxAttempts > 1
                        ? $"Попытка {p.Attempt} из {p.MaxAttempts}"
                        : "Сжатие";

                    StageText = $"{attemptText} • Страница {p.CurrentPage} из {p.TotalPages} • {p.Dpi} DPI, JPEG {p.JpegQuality}";
                });

                var (resultPath, error) = await service.CompressWithErrorAsync(
                    SourceFilePath, TargetFilePath, Quality, UseGrayscale, progressReporter);

                if (resultPath != null)
                {
                    FileInfo info = new FileInfo(resultPath);
                    ResultText = $"Готово! {info.Length / 1024.0 / 1024.0:F2} МБ";
                    success = true;
                }
                else
                {
                    ResultText = error ?? "Неизвестная ошибка";
                }
            }
            finally
            {
                IsCompressing = false;
                StageText = "";

                if (success)
                {
                    Progress = 100;
                }
            }
        }
    }
}