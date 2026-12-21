using Microsoft.Win32;
using MsBox.Avalonia;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PDF_reader.Services.Associations
{
    public class WindowsPdfAssociationStrategy : IPdfAssociationStrategy
    {
        private const string ProgId = "PDFushion.PDF";
        private const string AppName = "PDFushion";
        private const string RegisteredAppName = "PDFushion";

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

        private const int SHCNE_ASSOCCHANGED = 0x08000000;
        private const int SHCNF_IDLIST = 0x0000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OPENASINFO
        {
            public string pcszFile;
            public string? pcszClass;
            public uint oaifInFlags;
        }

        [Flags]
        private enum OPEN_AS_INFO_FLAGS : uint
        {
            OAIF_ALLOW_REGISTRATION = 0x00000001,
            OAIF_REGISTER_EXT = 0x00000002,
            OAIF_EXEC = 0x00000004,
            OAIF_FORCE_REGISTRATION = 0x00000008,
            OAIF_HIDE_REGISTRATION = 0x00000010,
            OAIF_URL_PROTOCOL = 0x00000020,
            OAIF_FILE_IS_URI = 0x00000040
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHOpenWithDialog(IntPtr hwndParent, ref OPENASINFO oainfo);

        public Task RegisterAsync()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return Task.CompletedTask;
            }

            string exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                return Task.CompletedTask;
            }

            string exeName = Path.GetFileName(exePath);

            try
            {
                using (var appPaths = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + exeName))
                {
                    appPaths?.SetValue("", exePath);
                    appPaths?.SetValue("Path", Path.GetDirectoryName(exePath) ?? "");
                }

                using (var progIdKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
                {
                    progIdKey?.SetValue("", "PDFushion PDF Document");
                    progIdKey?.SetValue("FriendlyTypeName", "PDF Document");

                    using var defaultIcon = progIdKey?.CreateSubKey("DefaultIcon");
                    defaultIcon?.SetValue("", exePath + ",0");

                    using var shell = progIdKey?.CreateSubKey(@"shell\open\command");
                    shell?.SetValue("", $"\"{exePath}\" \"%1\"");
                }

                using (var pdfKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.pdf\OpenWithProgids"))
                {
                    pdfKey?.SetValue(ProgId, "");
                }

                using (var caps = Registry.CurrentUser.CreateSubKey(@"Software\PDFushion\Capabilities"))
                {
                    caps?.SetValue("ApplicationName", AppName);
                    caps?.SetValue("ApplicationDescription", "Просмотр и обработка PDF");

                    using var fileAssoc = caps?.CreateSubKey("FileAssociations");
                    fileAssoc?.SetValue(".pdf", ProgId);
                }

                using (var regApps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                {
                    regApps?.SetValue(RegisteredAppName, @"Software\PDFushion\Capabilities");
                }

                using (var appKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\" + exeName + @"\shell\open\command"))
                {
                    appKey?.SetValue("", $"\"{exePath}\" \"%1\"");
                }

                SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception ex)
            {
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }

            return Task.CompletedTask;
        }

        public async Task<bool> RequestDefaultAsync(string? samplePdfPath = null)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return false;
            }

            bool createdTemp = false;
            string pdfPath;

            if (!string.IsNullOrWhiteSpace(samplePdfPath) && File.Exists(samplePdfPath))
            {
                pdfPath = samplePdfPath;
            }
            else
            {
                pdfPath = CreateSamplePdf();
                createdTemp = true;
            }

            try
            {
                await ShowOpenWithDialogAsync(pdfPath);

                await Task.Delay(1500);

                return true;
            }
            catch (Exception ex)
            {
                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                return false;
            }
            finally
            {
                if (createdTemp)
                {
                    try
                    {
                        File.Delete(pdfPath);
                    } 
                    catch(Exception ex)
                    {
                        await MessageBoxManager.GetMessageBoxStandard("Ошибка!", ex.Message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                    }
                }
            }
        }

        private static Task ShowOpenWithDialogAsync(string pdfPath)
        {
            return Task.Run(() =>
            {
                var info = new OPENASINFO
                {
                    pcszFile = pdfPath,
                    pcszClass = null,
                    oaifInFlags = (uint)(
                        OPEN_AS_INFO_FLAGS.OAIF_ALLOW_REGISTRATION |
                        OPEN_AS_INFO_FLAGS.OAIF_REGISTER_EXT |
                        OPEN_AS_INFO_FLAGS.OAIF_EXEC |
                        OPEN_AS_INFO_FLAGS.OAIF_FORCE_REGISTRATION)
                };

                int hr = SHOpenWithDialog(IntPtr.Zero, ref info);
            });
        }

        public Task<bool> IsDefaultAsync()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return Task.FromResult(false);
            }

            try
            {
                using var userChoice = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\UserChoice");

                var progId = userChoice?.GetValue("ProgId")?.ToString();
                return Task.FromResult(string.Equals(progId, ProgId, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        private static string CreateSamplePdf()
        {
            string path = Path.Combine(Path.GetTempPath(), $"pdfushion_sample_{Guid.NewGuid():N}.pdf");

            const string minimalPdf =
                "%PDF-1.4\n" +
                "1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n" +
                "2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n" +
                "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>endobj\n" +
                "xref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000052 00000 n \n0000000101 00000 n \n" +
                "trailer<</Size 4/Root 1 0 R>>\nstartxref\n160\n%%EOF";

            File.WriteAllText(path, minimalPdf);
            return path;
        }
    }
}