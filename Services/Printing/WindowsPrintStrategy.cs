using MsBox.Avalonia;
using PDF_reader.Model;
using PdfiumViewer;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Printing;
using System.IO;
using System.Management;
using System.Threading;
using System.Threading.Tasks;

namespace PDF_reader.Services.Printing
{
    public class WindowsPrintStrategy : IPrintStrategy
    {
        public string? LastError { get; private set; }

        public Task<List<string>> GetPrintersAsync()
        {
            var result = new List<string>();

            try
            {
                var installed = PrinterSettings.InstalledPrinters;
                foreach (string printer in installed)
                    result.Add(printer);
            }
            catch (Exception ex)
            {
                string message = $"Установленные принтеры - поиск провален. {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            if (result.Count == 0)
            {
                result = GetPrintersViaWmi();
            }

            if (result.Count == 0)
            {
                result = GetPrintersViaRegistry();
            }

            return Task.FromResult(result);
        }

        private static List<string> GetPrintersViaWmi()
        {
            var result = new List<string>();
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Printer");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["Name"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        result.Add(name);
                    }
                }
            }
            catch (Exception ex)
            {
                string message = $"WMI - ошибка! {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }
            return result;
        }

        private static List<string> GetPrintersViaRegistry()
        {
            var result = new List<string>();
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Print\Printers");
                if (key == null)
                {
                    return result;
                }

                foreach (var subKeyName in key.GetSubKeyNames())
                {
                    result.Add(subKeyName);
                }
            }
            catch (Exception ex)
            {
                string message = $"Регистрация принтеров VIA - произошла ошибка! {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }
            return result;
        }

        public Task<string?> GetDefaultPrinterAsync()
        {
            try
            {
                var s = new PrinterSettings();
                if (s.IsValid && !string.IsNullOrWhiteSpace(s.PrinterName))
                {
                    return Task.FromResult<string?>(s.PrinterName);
                }
            }
            catch (Exception ex)
            {
                string message = $"Инициализация GDI - произошла ошибка! {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Printer WHERE Default = TRUE");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["Name"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        return Task.FromResult<string?>(name);
                    }
                }
            }
            catch (Exception ex)
            {
                string message = $"Регистрация принтеров WMI - произошла ошибка! {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows");
                var device = key?.GetValue("Device")?.ToString();
                if (!string.IsNullOrWhiteSpace(device))
                {
                    int comma = device.IndexOf(',');
                    var name = comma > 0 ? device.Substring(0, comma) : device;
                    return Task.FromResult<string?>(name);
                }
            }
            catch (Exception ex)
            {
                string message = $"Регистрация принтеров произошла ошибка! {ex.Message}";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            return Task.FromResult<string?>(null);
        }

        public Task<bool> PrintAsync(PrintSettings settings, IProgress<int>? progress = null)
        {
            LastError = null;

            return Task.Run(() =>
            {
                bool result = false;
                Exception? captured = null;

                var thread = new Thread(() =>
                {
                    try
                    {
                        result = PrintOnStaThread(settings, progress);
                    }
                    catch (Exception ex)
                    {
                        captured = ex;
                        MessageBoxManager.GetMessageBoxStandard("Ошибка!", captured.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                    }
                });

                thread.SetApartmentState(ApartmentState.STA);
                thread.IsBackground = true;
                thread.Start();
                thread.Join();

                if (captured != null)
                {
                    LastError = captured.Message;
                    return false;
                }
                return result;
            });
        }

        private bool PrintOnStaThread(PrintSettings settings, IProgress<int>? progress)
        {
            if (!File.Exists(settings.FilePath))
            {
                LastError = $"Файл не найден: {settings.FilePath}";
                return false;
            }

            var printerSettings = new PrinterSettings
            {
                PrinterName = settings.PrinterName,
                Copies = (short)Math.Max(1, settings.Copies),
            };

            if (!printerSettings.IsValid)
            {
                LastError = $"Принтер недоступен: '{settings.PrinterName}'";
                return false;
            }

            if (settings.Duplex != DuplexMode.OneSided)
            {
                if (!printerSettings.CanDuplex)
                {
                    LastError = $"Принтер '{settings.PrinterName}' не поддерживает двустороннюю печать.";
                    return false;
                }
                printerSettings.Duplex = Duplex.Vertical;
            }

            var pageSettings = new PageSettings(printerSettings)
            {
                Margins = new Margins(0, 0, 0, 0)
            };

            foreach (PaperSize ps in printerSettings.PaperSizes)
            {
                if (ps.Kind == PaperKind.A4)
                {
                    pageSettings.PaperSize = ps;
                    break;
                }
            }

            try
            {
                using var document = PdfiumViewer.PdfDocument.Load(settings.FilePath);
                using var printDocument = document.CreatePrintDocument(PdfPrintMode.ShrinkToMargin);

                printDocument.PrinterSettings = printerSettings;
                printDocument.DefaultPageSettings = pageSettings;
                printDocument.PrintController = new StandardPrintController();

                if (settings.RangeMode == PrintRangeMode.SinglePage)
                {
                    printDocument.PrinterSettings.PrintRange = PrintRange.SomePages;
                    printDocument.PrinterSettings.FromPage = settings.SinglePageIndex + 1;
                    printDocument.PrinterSettings.ToPage = settings.SinglePageIndex + 1;
                }
                else
                {
                    printDocument.PrinterSettings.PrintRange = PrintRange.AllPages;
                }

                printDocument.Print();
                progress?.Report(100);
                return true;
            }
            catch (InvalidPrinterException ex)
            {
                LastError = $"Принтер недоступен: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                LastError = $"Ошибка печати: {ex.Message}";
                return false;
            }
        }
    }
}