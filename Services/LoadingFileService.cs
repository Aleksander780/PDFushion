using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using MsBox.Avalonia;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Interfaces;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class LoadingFileService : IService<string>, ILifeCycle
    {
        private static readonly Lazy<Task> Warmup = new(WarmupAsync, LazyThreadSafetyMode.ExecutionAndPublication);
        private CancellationTokenSource? _warmupCts;
        private Window? _window;
        private readonly FilePickerFileType[] types =
        {
            new FilePickerFileType("PDF-документ")
            {
                Patterns = new[] { "*.pdf" },
                MimeTypes = new[] { "application/pdf" }
            },
            new FilePickerFileType("Все файлы")
            {
                Patterns = new[] { "*.*" }
            }
        };
        private readonly object _lock = new();
        private static readonly byte[] MinimalPdfBytes = BuildMinimalPdf();

        public void StartLifeCycle()
        {
            lock (_lock)
            {
                _warmupCts?.Cancel();
                _warmupCts?.Dispose();
                _warmupCts = new CancellationTokenSource();
            }

            _window = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Warmup.Value;
                }
                catch (Exception ex)
                {
                    await MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                    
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
                _window = null;
            }
        }

        private static async Task WarmupAsync()
        {
            await Task.Run(() =>
            {
                try
                {
                    using var stream = new MemoryStream(MinimalPdfBytes);
                    _ = PDFtoImage.Conversion.GetPageCount(stream);
                }
                catch (Exception ex)
                {
                    MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                }
            });
        }

        private static byte[] BuildMinimalPdf()
        {
            const string pdf =
                "%PDF-1.4\n" +
                "1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n" +
                "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n" +
                "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>endobj\n" +
                "xref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000052 00000 n \n0000000101 00000 n \n" +
                "trailer<</Size 4/Root 1 0 R>>\nstartxref\n160\n%%EOF";

            return System.Text.Encoding.ASCII.GetBytes(pdf);
        }

        public async Task<string?> ExecuteAsync()
        {
            try
            {
                if (_window is null)
                {
                    return null;
                }

                var storage = _window.StorageProvider;
                if (storage is null || !storage.CanOpen)
                {
                    return null;
                }

                var options = new FilePickerOpenOptions
                {
                    Title = "Выберите PDF-файл",
                    AllowMultiple = false,
                    FileTypeFilter = types
                };

                var files = await storage.OpenFilePickerAsync(options);
                var file = files?.FirstOrDefault();
                if (file is null) return null;

                string? localPath = file.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
                {
                    if (file.Path.IsFile)
                    {
                        localPath = file.Path.LocalPath;
                    }
                }

                if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
                {
                    return null;
                }

                return await ProcessSelectedFileAsync(localPath);
            }
            catch (Exception ex)
            {
                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                return null;
            }
        }

        public async Task<string?> ProcessSelectedFileAsync(string localPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
                {
                    string message = "Путь пустой или файл не найден";
                    await MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                    return null;
                }

                var passwordService = ServiceLocatorSingleton.Instance.GetService<PdfPasswordService>();

                bool encrypted = passwordService.IsEncrypted(localPath);
                
                if (encrypted)
                {
                    var dialogService = ServiceLocatorSingleton.Instance.GetService<PasswordDialogService>();

                    while (true)
                    {
                        string? password = await dialogService.RequestPasswordAsync(localPath);
                        
                        if (password is null)
                        {
                            return null;
                        }

                        bool ok = passwordService.TryOpen(localPath, password);
                        
                        if (ok)
                        {
                            string? decryptedPath = passwordService.DecryptToTemp(localPath, password);
                            
                            if (decryptedPath is null)
                            {

                                string message = "Не удалось расшифровать файл!";
                                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();

                                return null;
                            }

                            CleanupOldTempFiles();
                            return decryptedPath;
                        }
                    }
                }

                return localPath;
            }
            catch (Exception ex)
            {
                string message = $"{ex.GetType().Name}: {ex.Message}";
                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                return null;
            }
        }

        private static void CleanupOldTempFiles()
        {
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (string file in Directory.EnumerateFiles(tempDir, "pdfdec_*.pdf"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddHours(-1))
                        {
                            File.Delete(file);
                        }
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
            catch (Exception ex)
            {
                string message = $"Ошибка очистки временных файлов: {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                
            }
        }
    }
}