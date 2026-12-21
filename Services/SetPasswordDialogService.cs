using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using MsBox.Avalonia;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Interfaces;
using PDF_reader.ViewModels;
using PDF_reader.Views;
using System;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class SetPasswordDialogService : IService<string?>, ILifeCycle
    {
        private bool _isInitialized;
        private bool _isDisposed;
        private Window? _window;

        private bool _isNewPasswordDialogOpen;
        private bool _isOpenPasswordDialogOpen;

        public void StartLifeCycle()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(SetPasswordDialogService));
            }

            if (_isInitialized)
            {
                return;
            }

            _window = (Application.Current?.ApplicationLifetime
                as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

            _isInitialized = true;
        }

        public Task ExecutingLifeCycleAsync()
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(SetPasswordDialogService));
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

            _window = null;
            _isInitialized = false;
            _isDisposed = true;
        }

        public Task<string?> ExecuteAsync()
        {
            return Task.FromResult<string?>(null);
        }

        public async Task<string?> RequestNewPasswordAsync(string filePath)
        {
            if (_isDisposed)
            {
                return null;
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (_isNewPasswordDialogOpen)
            {
                return null;
            }

            _isNewPasswordDialogOpen = true;

            try
            {
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

                var vm = new SetPasswordViewModel(Path.GetFileName(filePath));

                var dialog = new Window
                {
                    Title = "Установка пароля",
                    Width = 420,
                    Height = 300,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    CanResize = false,
                    CanMinimize = false,
                    CanMaximize = false,
                    Content = new SetPasswordView { DataContext = vm }
                };

                string? result = null;
                bool finished = false;

                vm.Finished += pwd =>
                {
                    if (finished)
                    {
                        return;
                    }

                    finished = true;
                    result = pwd;

                    Dispatcher.UIThread.Post(() => dialog.Close(), DispatcherPriority.Background);
                };

                await ShowWindowAsync(dialog);

                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

                return result;
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка установки пароля: {ex.Message}");
                return null;
            }
            finally
            {
                _isNewPasswordDialogOpen = false;
            }
        }

        public async Task<(string? Password, string? OutputPath)> RequestNewPasswordAndPathAsync(
            string inputFilePath, string suggestedName)
        {
            if (_isDisposed)
            {
                return (null, null);
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            string? password = await RequestNewPasswordAsync(inputFilePath);
            if (password is null)
            {
                return (null, null);
            }

            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            try
            {
                var encryptService = ServiceLocatorSingleton.Instance.GetService<PdfEncryptService>();
                string? outputPath = await encryptService.PickOutputPathAsync(suggestedName);

                if (outputPath is null)
                {
                    return (null, null);
                }

                return (password, outputPath);
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка выбора пути сохранения: {ex.Message}");
                return (null, null);
            }
        }

        public async Task<string?> RequestPasswordForOpenAsync(string filePath)
        {
            if (_isDisposed)
            {
                return null;
            }

            if (!_isInitialized)
            {
                StartLifeCycle();
            }

            if (_isOpenPasswordDialogOpen)
            {
                return null;
            }

            _isOpenPasswordDialogOpen = true;

            try
            {
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

                var vm = new PasswordDialogViewModel(Path.GetFileName(filePath));

                var dialog = new Window
                {
                    Title = $"Пароль для {Path.GetFileName(filePath)}",
                    Width = 420,
                    Height = 260,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    CanResize = false,
                    CanMinimize = false,
                    CanMaximize = false,
                    Background = Avalonia.Media.Brushes.White,
                    Content = new PasswordDialogView { DataContext = vm }
                };

                string? result = null;
                bool finished = false;

                vm.Finished += pwd =>
                {
                    if (finished)
                    {
                        return;
                    }

                    if (string.IsNullOrEmpty(pwd))
                    {
                        vm.ShowError("Введите пароль.");
                        return;
                    }

                    finished = true;
                    result = pwd;

                    Dispatcher.UIThread.Post(() => dialog.Close(), DispatcherPriority.Background);
                };

                await ShowWindowAsync(dialog);

                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

                return result;
            }
            catch (Exception ex)
            {
                await ShowErrorAsync($"Ошибка ввода пароля: {ex.Message}");
                return null;
            }
            finally
            {
                _isOpenPasswordDialogOpen = false;
            }
        }

        private async Task ShowWindowAsync(Window dialog)
        {
            if (_window != null)
            {
                await dialog.ShowDialog(_window);
            }
            else
            {
                dialog.Show();
            }
        }

        private static async Task ShowErrorAsync(string message)
        {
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
            catch
            {
                // ignore
            }
        }
    }
}