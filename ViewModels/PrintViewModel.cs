using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using MsBox.Avalonia;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Model;
using PDF_reader.Services;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace PDF_reader.ViewModels
{
    public partial class PrintViewModel : ViewModelBase
    {
        private readonly PdfPrintService _printService = ServiceLocatorSingleton.Instance.GetService<PdfPrintService>();

        private string _currentFilePath = string.Empty;
        private string _documentName = string.Empty;
        private int _pageCount;
        private string? _selectedPrinter;
        private bool _printAllPages = true;
        private bool _printSinglePage;
        private int _singlePageNumber = 1;
        private bool _oneSided = true;
        private bool _twoSided;
        private int _copies = 1;
        private string _statusMessage = string.Empty;
        private bool _isPrinting;
        private int _printProgress;

        public ObservableCollection<string> Printers { get; } = new();

        public string CurrentFilePath
        {
            get => _currentFilePath;
            set => SetProperty(ref _currentFilePath, value);
        }

        public string DocumentName
        {
            get => _documentName;
            set => SetProperty(ref _documentName, value);
        }

        public int PageCount
        {
            get => _pageCount;
            set
            {
                if (!SetProperty(ref _pageCount, Math.Max(0, value)))
                {
                    return;
                }

                if (_singlePageNumber > _pageCount && _pageCount > 0)
                {
                    SinglePageNumber = _pageCount;
                }
            }
        }

        public string? SelectedPrinter
        {
            get => _selectedPrinter;
            set => SetProperty(ref _selectedPrinter, value);
        }

        public bool PrintAllPages
        {
            get => _printAllPages;
            set
            {
                if (!SetProperty(ref _printAllPages, value))
                {
                    return;
                }

                if (value)
                {
                    PrintSinglePage = false;
                }
            }
        }

        public bool PrintSinglePage
        {
            get => _printSinglePage;
            set
            {
                if (!SetProperty(ref _printSinglePage, value))
                {
                    return;
                }

                if (value)
                {
                    PrintAllPages = false;
                }
            }
        }

        public int SinglePageNumber
        {
            get => _singlePageNumber;
            set
            {
                int max = Math.Max(1, PageCount);
                SetProperty(ref _singlePageNumber, Math.Clamp(value, 1, max));
            }
        }

        public bool OneSided
        {
            get => _oneSided;
            set
            {
                if (!SetProperty(ref _oneSided, value))
                {
                    return;
                }

                if (value)
                {
                    TwoSided = false;
                }
            }
        }

        public bool TwoSided
        {
            get => _twoSided;
            set
            {
                if (!SetProperty(ref _twoSided, value))
                {
                    return;
                }

                if (value)
                {
                    OneSided = false;
                }
            }
        }

        public int Copies
        {
            get => _copies;
            set => SetProperty(ref _copies, Math.Clamp(value, 1, 99));
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set => SetProperty(ref _statusMessage, value);
        }

        public bool IsPrinting
        {
            get => _isPrinting;
            set => SetProperty(ref _isPrinting, value);
        }

        public int PrintProgress
        {
            get => _printProgress;
            set => SetProperty(ref _printProgress, value);
        }

        public PrintViewModel()
        {
            PrintAllPages = true;
            OneSided = true;
            _ = LoadPrintersAsync();
        }

        public PrintViewModel(PdfDocumentModel document) : this()
        {
            if (document == null)
            {
                return;
            }

            CurrentFilePath = document.FilePath;
            DocumentName = System.IO.Path.GetFileName(document.FilePath);
            PageCount = document.PageCount;
        }

        [RelayCommand]
        private void Close()
        {
            PagesNavigatorSingleton.Instance.GoBack();
        }

        [RelayCommand(CanExecute = nameof(CanPrint))]
        private async Task Print()
        {
            await DoPrintAsync();
        }

        private bool CanPrint()
        {
            return !IsPrinting;
        }

        private async Task LoadPrintersAsync()
        {
            try
            {
                var list = await _printService.GetInstalledPrintersAsync();
                Printers.Clear();

                foreach (var p in list)
                {
                    Printers.Add(p);
                }

                var def = await _printService.GetDefaultPrinterAsync();
                if (!string.IsNullOrWhiteSpace(def) && Printers.Contains(def))
                {
                    SelectedPrinter = def;
                }
                else if (Printers.Count > 0)
                {
                    SelectedPrinter = Printers[0];
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Не удалось получить список принтеров: {ex.Message}";
            }
        }

        private async Task DoPrintAsync()
        {
            if (IsPrinting)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(CurrentFilePath))
            {
                await ShowErrorDialogAsync("Не указан файл для печати.");
                return;
            }

            if (PageCount <= 0)
            {
                await ShowErrorDialogAsync("Не удалось определить число страниц документа.");
                return;
            }

            IsPrinting = true;
            PrintProgress = 0;
            StatusMessage = "Подготовка к печати...";

            try
            {
                if (PrintSinglePage)
                {
                    if (SinglePageNumber < 1)
                    {
                        SinglePageNumber = 1;
                    }

                    if (SinglePageNumber > PageCount)
                    {
                        SinglePageNumber = PageCount;
                    }
                }

                PrintRangeMode rangeMode;
                if (PrintSinglePage)
                {
                    rangeMode = PrintRangeMode.SinglePage;
                }
                else
                {
                    rangeMode = PrintRangeMode.AllPages;
                }

                int singlePageIndex = 0;
                if (PrintSinglePage)
                {
                    singlePageIndex = Math.Max(0, SinglePageNumber - 1);
                }

                DuplexMode duplexMode;
                if (TwoSided)
                {
                    duplexMode = DuplexMode.TwoSidedLongEdge;
                }
                else
                {
                    duplexMode = DuplexMode.OneSided;
                }

                var settings = new PrintSettings
                {
                    FilePath = CurrentFilePath,
                    PrinterName = SelectedPrinter,
                    PageCount = PageCount,
                    RangeMode = rangeMode,
                    SinglePageIndex = singlePageIndex,
                    Duplex = duplexMode,
                    Copies = Math.Max(1, Copies),
                    Dpi = 150
                };

                var progress = new Progress<int>(p =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        PrintProgress = p;
                    });
                });

                bool ok = await _printService.PrintAsync(settings, progress);

                if (ok)
                {
                    StatusMessage = "Печать отправлена.";
                }
                else
                {
                    string error;
                    if (string.IsNullOrWhiteSpace(_printService.LastError))
                    {
                        error = "Неизвестная ошибка печати.";
                    }
                    else
                    {
                        error = _printService.LastError;
                    }

                    StatusMessage = $"Ошибка печати: {error}";
                    await ShowErrorDialogAsync($"Не удалось напечатать документ.\n\n{error}");
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Ошибка печати: {ex.Message}";
                await ShowErrorDialogAsync($"Исключение при печати:\n\n{ex.Message}");
            }
            finally
            {
                IsPrinting = false;
            }
        }

        private static async Task ShowErrorDialogAsync(string message)
        {
            try
            {
                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await MessageBoxManager.GetMessageBoxStandard(
                        "Ошибка печати",
                        message,
                        MsBox.Avalonia.Enums.ButtonEnum.Ok,
                        MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PrintViewModel] ShowErrorDialog failed: {ex.Message}");
            }
        }
    }
}