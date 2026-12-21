using Avalonia.Threading;
using iText.Kernel.Pdf;
using iText.Kernel.Exceptions;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using PDF_reader.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PDF_reader.Services
{
    public class PdfPasswordService : IService<bool>, ILifeCycle
    {
        private static readonly object ErrorLock = new();
        private static bool _isErrorDialogOpen;

        private readonly HashSet<string> _tempFiles = new();
        private readonly object _tempLock = new();

        public void StartLifeCycle()
        {
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (var file in Directory.EnumerateFiles(tempDir, "pdfdec_*.pdf"))
                {
                    TryDelete(file);
                }
            }
            catch
            {
            }
        }

        public Task ExecutingLifeCycleAsync()
        {
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            lock (_tempLock)
            {
                foreach (var path in _tempFiles)
                {
                    TryDelete(path);
                }
                _tempFiles.Clear();
            }

            GC.SuppressFinalize(this);
        }

        public Task<bool> ExecuteAsync()
        {
            return Task.FromResult(false);
        }

        public bool IsEncrypted(string filePath)
        {
            if (!ValidateFile(filePath))
            {
                return false;
            }

            try
            {
                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = new PdfReader(fileStream);
                using var doc = new PdfDocument(reader);

                return reader.IsEncrypted();
            }
            catch (BadPasswordException)
            {
                return true;
            }
            catch (Exception ex)
            {
                ShowError("Ошибка проверки шифрования PDF", $"Файл: {Path.GetFileName(filePath)}\n\n{ex.GetType().Name}: {ex.Message}");
                return false;
            }
        }

        public bool TryOpen(string filePath, string password)
        {
            if (!ValidateFile(filePath))
            {
                return false;
            }

            try
            {
                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = CreateReader(fileStream, password);
                using var doc = new PdfDocument(reader);

                _ = doc.GetNumberOfPages();
                return true;
            }
            catch (BadPasswordException ex)
            {
                return false;
            }
            catch (Exception ex)
            {
                ShowError("Ошибка открытия PDF", $"Файл: {Path.GetFileName(filePath)}\n\n{ex.GetType().Name}: {ex.Message}");
                return false;
            }
        }

        public string? DecryptToTemp(string filePath, string password)
        {
            if (!ValidateFile(filePath))
            {
                return null;
            }

            string tempPath = Path.Combine(
                Path.GetTempPath(),
                $"pdfdec_{Guid.NewGuid():N}.pdf");

            try
            {
                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var reader = CreateReader(fileStream, password);

                var writerProps = new WriterProperties()
                    .SetPdfVersion(PdfVersion.PDF_2_0);

                using (var writer = new PdfWriter(tempPath, writerProps))
                using (var doc = new PdfDocument(reader, writer))
                {
                    _ = doc.GetNumberOfPages();
                }

                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
                {
                    TryDelete(tempPath);
                    ShowError("Ошибка расшифровки PDF", "Временный файл пуст или не создан.");
                    return null;
                }

                RegisterTemp(tempPath);
                return tempPath;
            }
            catch (Exception ex)
            {
                TryDelete(tempPath);
                ShowError("Ошибка расшифровки PDF", $"Файл: {Path.GetFileName(filePath)}\n\n{ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }

        private static bool ValidateFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return false;
            }

            if (!File.Exists(filePath))
            {
                return false;
            }

            return true;
        }

        private static PdfReader CreateReader(FileStream stream, string password)
        {
            var props = new ReaderProperties();
            props.SetPassword(System.Text.Encoding.UTF8.GetBytes(password));

            var reader = new PdfReader(stream, props);
            reader.SetUnethicalReading(true);
            return reader;
        }

        private void RegisterTemp(string path)
        {
            lock (_tempLock)
            {
                _tempFiles.Add(path);
            }
        }

        private static void ShowError(string title, string message)
        {
            lock (ErrorLock)
            {
                if (_isErrorDialogOpen)
                {
                    return;
                }

                _isErrorDialogOpen = true;
            }

            try
            {
                Dispatcher.UIThread.Post(async () =>
                {
                    try
                    {
                        await MessageBoxManager.GetMessageBoxStandard(
                            title,
                            message,
                            ButtonEnum.Ok,
                            Icon.Error).ShowAsync();
                    }
                    catch
                    {
                    }
                    finally
                    {
                        lock (ErrorLock)
                        {
                            _isErrorDialogOpen = false;
                        }
                    }
                });
            }
            catch
            {
                lock (ErrorLock)
                {
                    _isErrorDialogOpen = false;
                }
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
            }
        }
    }
}