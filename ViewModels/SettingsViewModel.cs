using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Services;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PDF_reader.ViewModels
{
    public partial class SettingsViewModel : ViewModelBase
    {
        private readonly PdfAssociationService _associationService;

        [ObservableProperty] private bool _isDefaultSet;
        [ObservableProperty] private string? _statusMessage;
        [ObservableProperty] private bool _isBusy;

        public SettingsViewModel()
        {
            _associationService = ServiceLocatorSingleton.Instance.GetService<PdfAssociationService>();

            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            await RefreshFromSystemAsync();
        }

        private async Task RefreshFromSystemAsync()
        {
            bool isDefault = await _associationService.IsDefaultAsync();

            IsDefaultSet = isDefault;

            if (isDefault)
            {
                StatusMessage = "PDFushion уже выбран приложением по умолчанию для PDF.";
            }
        }

        [RelayCommand]
        private async Task SetAsDefault()
        {
            if (IsBusy) return;
            IsBusy = true;

            try
            {
                await _associationService.RegisterAsync();

                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    StatusMessage = "Открываем системный диалог выбора приложения...";
                }
                else
                {
                    StatusMessage = "Назначаем PDFushion обработчиком PDF...";
                }

                bool opened = await _associationService.RequestDefaultAsync();

                if (opened)
                {
                    await Task.Delay(500);

                    bool isDefault = await _associationService.IsDefaultAsync();
                    IsDefaultSet = isDefault;

                    if (isDefault)
                    {
                        StatusMessage = "PDFushion назначен приложением по умолчанию для PDF.";
                    }
                    else
                    {
                        StatusMessage = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                            ? "Диалог закрыт, но PDFushion не выбран. Попробуйте ещё раз или выберите вручную: Параметры → Приложения → Приложения по умолчанию → Выбор стандартных приложений для типов файлов → .pdf → PDFushion."
                            : "PDFushion не назначен обработчиком PDF. Убедитесь, что установлен пакет xdg-utils.";
                    }
                }
                else
                {
                    StatusMessage = "Не удалось открыть диалог выбора приложения.";
                    IsDefaultSet = false;
                }
            }
            catch (System.Exception ex)
            {
                StatusMessage = $"Ошибка: {ex.Message}";
                IsDefaultSet = false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task RefreshState()
        {
            await RefreshFromSystemAsync();
        }

        [RelayCommand]
        private void Close()
        {
            PagesNavigatorSingleton.Instance.GoBack();
        }
    }
}