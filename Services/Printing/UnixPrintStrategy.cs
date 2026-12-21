using MsBox.Avalonia;
using PDF_reader.Model;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Services.Printing
{
    public class UnixPrintStrategy : IPrintStrategy
    {
        public string? LastError { get; private set; }

        public Task<List<string>> GetPrintersAsync()
        {
            var result = new List<string>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "lpstat",
                    Arguments = "-a",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    return Task.FromResult(result);
                }

                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(2000);

                foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    int space = line.IndexOf(' ');
                    if (space > 0)
                    {
                        result.Add(line.Substring(0, space).Trim());
                    }
                }
            }
            catch (Exception ex)
            {
                string message = $"[UnixPrint] lpstat -a: {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            return Task.FromResult(result);
        }

        public Task<string?> GetDefaultPrinterAsync()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "lpstat",
                    Arguments = "-d",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    return Task.FromResult<string?>(null);
                }

                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(2000);

                int colon = output.IndexOf(':');
                return Task.FromResult(colon >= 0 ? output.Substring(colon + 1).Trim() : null);
            }
            catch
            {
                return Task.FromResult<string?>(null);
            }
        }

        public async Task<bool> PrintAsync(PrintSettings settings, IProgress<int>? progress = null)
        {
            LastError = null;
            string tempPdf = Path.Combine(Path.GetTempPath(), $"print_{Guid.NewGuid():N}.pdf");

            try
            {
                progress?.Report(10);

                await Task.Run(() =>
                {
                    using var reader = new iText.Kernel.Pdf.PdfReader(settings.FilePath);
                    using var srcDoc = new iText.Kernel.Pdf.PdfDocument(reader);

                    if (settings.PageCount <= 0)
                    {
                        settings.PageCount = srcDoc.GetNumberOfPages();
                    }

                    settings.Normalize();

                    int[] pages = BuildPageList(settings);
                    if (pages.Length == 0)
                    {
                        string message = "Пустой диапазон страниц.";
                        MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                        throw new InvalidOperationException(message);
                    }

                    using var writer = new iText.Kernel.Pdf.PdfWriter(tempPdf);
                    using var outDoc = new iText.Kernel.Pdf.PdfDocument(writer);

                    foreach (int pageIndex in pages)
                    {
                        if (pageIndex < 0 || pageIndex >= srcDoc.GetNumberOfPages())
                        {
                            string message = $"Страница {pageIndex} вне диапазона PDF.";
                            MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                            throw new InvalidOperationException(message);
                        }
                        srcDoc.CopyPagesTo(pageIndex + 1, pageIndex + 1, outDoc);
                    }
                });

                progress?.Report(30);

                var args = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(settings.PrinterName))
                {
                    args.Append($"-d \"{EscapeArg(settings.PrinterName)}\" ");
                }

                int copies = Math.Max(1, settings.Copies);
                if (copies > 1)
                {
                    args.Append($"-n {copies} ");
                }

                string sides = settings.Duplex switch
                {
                    DuplexMode.TwoSidedLongEdge => "two-sided-long-edge",
                    _ => "one-sided"
                };
                args.Append($"-o sides={sides} ");
                args.Append($"\"{EscapeArg(tempPdf)}\"");

                var psi = new ProcessStartInfo
                {
                    FileName = "lp",
                    Arguments = args.ToString(),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    LastError = "Не удалось запустить утилиту lp.";
                    return false;
                }

                string stdErr = await proc.StandardError.ReadToEndAsync();
                string stdOut = await proc.StandardOutput.ReadToEndAsync();
                await proc.WaitForExitAsync();

                if (proc.ExitCode != 0)
                {
                    LastError = $"lp завершился с кодом {proc.ExitCode}: {stdErr.Trim()}";
                    return false;
                }

                progress?.Report(100);
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                
                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", LastError, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                
                return false;
            }
            finally
            {
                ScheduleCleanup(tempPdf);
            }
        }

        private static string EscapeArg(string s) => s.Replace("\"", "\\\"");

        private static void ScheduleCleanup(string path)
        {
            Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ =>
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                } 
                catch (Exception ex)
                {
                    MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                }
            });
        }

        private static int[] BuildPageList(PrintSettings settings)
        {
            if (settings.RangeMode == PrintRangeMode.SinglePage)
            {
                if (settings.SinglePageIndex < 0 || settings.SinglePageIndex >= settings.PageCount)
                {
                    return Array.Empty<int>();
                }

                return new[] { settings.SinglePageIndex };
            }

            var all = new int[settings.PageCount];
            for (int i = 0; i < settings.PageCount; i++)
            {
                all[i] = i;
            }

            return all;
        }
    }
}