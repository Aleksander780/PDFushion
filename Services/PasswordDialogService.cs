using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using MsBox.Avalonia;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Interfaces;
using PDF_reader.ViewModels;
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PasswordDialogService : IService<string?>, ILifeCycle
    {
        private static readonly Lazy<Task> Warmup = new(WarmupAsync, LazyThreadSafetyMode.ExecutionAndPublication);
        private CancellationTokenSource? _warmupCts;
        private readonly object _lock = new();

        public void StartLifeCycle()
        {
            lock (_lock)
            {
                _warmupCts?.Cancel();
                _warmupCts?.Dispose();
                _warmupCts = new CancellationTokenSource();
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await Warmup.Value;
                }
                catch (Exception ex)
                {
                    MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
                }
            });
        }

        public Task ExecutingLifeCycleAsync() => Task.CompletedTask;

        public void Dispose()
        {
            lock (_lock)
            {
                _warmupCts?.Cancel();
                _warmupCts?.Dispose();
                _warmupCts = null;
            }
        }

        public Task<string?> ExecuteAsync() => Task.FromResult<string?>(null);

        private static async Task WarmupAsync()
        {
            await Task.Run(() =>
            {
                try
                {
                    using var ms = new MemoryStream(MinimalPdfBytes);
                    using var reader = new iText.Kernel.Pdf.PdfReader(ms);
                    using var doc = new iText.Kernel.Pdf.PdfDocument(reader);
                    _ = doc.GetNumberOfPages();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[PasswordDialogService] WarmupAsync: {ex.Message}");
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

        public async Task<string?> RequestPasswordAsync(string filePath)
        {
            PdfPasswordService passwordService = ServiceLocatorSingleton.Instance.GetService<PdfPasswordService>();
            PasswordDialogViewModel vm = new PasswordDialogViewModel(Path.GetFileName(filePath));

            Window window = new Window
            {
                Title = "Пароль PDF",
                Width = 440,
                Height = 260,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                CanResize = false,
                Content = new PDF_reader.Views.PasswordDialogView { DataContext = vm }
            };

            var lifetime = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime);
            var owner = lifetime?.MainWindow;

            string? result = null;

            vm.Finished += pwd =>
            {
                if (pwd is null)
                {
                    result = null;
                    window.Close();
                    return;
                }

                if (passwordService.TryOpen(filePath, pwd))
                {
                    result = pwd;
                    window.Close();
                }
                else
                {
                    vm.ShowError("Неверный пароль. Попробуйте снова.");
                }
            };

            if (owner != null)
            {
                await window.ShowDialog(owner);
            }
            else
            {
                window.Show();
            }

            return result;
        }
    }
}