using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using iText.Kernel.Pdf;
using MsBox.Avalonia;
using PDF_reader.Interfaces;
using System;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PdfEncryptService : IService<string?>, ILifeCycle
    {
        private Window _window;
        public void StartLifeCycle()
        {
            _window = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow!;
        }
        public Task ExecutingLifeCycleAsync() => Task.CompletedTask;
        public void Dispose() { }
        public Task<string?> ExecuteAsync() => Task.FromResult<string?>(null);

        public async Task<string?> PickOutputPathAsync(string suggestedName)
        {
            try
            {
                if (_window is null)
                {
                    return null;
                }

                var storage = _window.StorageProvider;
                if (storage is null || !storage.CanSave)
                {
                    return null;
                }

                var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Сохранить защищённый PDF",
                    SuggestedFileName = suggestedName,
                    DefaultExtension = "pdf",
                    FileTypeChoices = new[]
                    {
                        new FilePickerFileType("PDF-документ")
                        {
                            Patterns = new[] { "*.pdf" },
                            MimeTypes = new[] { "application/pdf" }
                        }
                    }
                });

                string? path = file?.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(path) && file?.Path?.IsFile == true)
                {
                    path = file.Path.LocalPath;
                }

                return string.IsNullOrWhiteSpace(path) ? null : path;
            }
            catch (Exception ex)
            {
                string message = $"[PickOutputPathAsync] {ex.GetType().Name}: {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
                return null;
            }
        }

        /// <summary>
        /// Устанавливает пароль на PDF (AES-256).
        /// Если outputPath == null — сохраняет рядом как {name}_protected.pdf.
        /// Возвращает путь к сохранённому файлу или null при ошибке.
        /// </summary>
        public string? EncryptToFile(string inputPath, string password, string? outputPath = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(inputPath) || !File.Exists(inputPath))
                {
                    return null;
                }

                if (string.IsNullOrEmpty(password))
                {
                    return null;
                }

                if (outputPath is null)
                {
                    string dir = Path.GetDirectoryName(inputPath);
                    string name = Path.GetFileNameWithoutExtension(inputPath);
                    outputPath = Path.Combine(dir, $"{name}_protected.pdf");
                }

                string targetPath = outputPath;
                bool sameFile = string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase);

                if (sameFile)
                {
                    targetPath = Path.Combine(Path.GetTempPath(), $"pdfenc_{Guid.NewGuid():N}.pdf");
                }

                var writerProps = new WriterProperties()
                    .SetPdfVersion(PdfVersion.PDF_2_0)
                    .SetStandardEncryption(
                        System.Text.Encoding.UTF8.GetBytes(password),
                        System.Text.Encoding.UTF8.GetBytes(password),
                        EncryptionConstants.ALLOW_PRINTING
                            | EncryptionConstants.ALLOW_COPY
                            | EncryptionConstants.ALLOW_MODIFY_CONTENTS,
                        EncryptionConstants.ENCRYPTION_AES_256);

                using (var inputStream = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new PdfReader(inputStream))
                using (var writer = new PdfWriter(targetPath, writerProps))
                using (var doc = new PdfDocument(reader, writer))
                {
                    _ = doc.GetNumberOfPages();
                }

                if (sameFile)
                {
                    File.Copy(targetPath, outputPath, overwrite: true);
                    TryDelete(targetPath);
                }

                return outputPath;
            }
            catch (Exception ex)
            {
                string message = $"[PickOutputPathAsync] {ex.GetType().Name}: {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
                return null;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}