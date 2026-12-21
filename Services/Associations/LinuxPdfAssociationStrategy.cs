using MsBox.Avalonia;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PDF_reader.Services.Associations
{
    public class LinuxPdfAssociationStrategy : IPdfAssociationStrategy
    {
        private const string DESKTOP_FILE_NAME = "pdfushion.desktop";

        public async Task RegisterAsync()
        {
            if (!OperatingSystem.IsLinux())
            {
                return;
            }

            try
            {
                string exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    return;
                }

                // Made .desktop-file in path ~/.local/share/applications
                string appsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "applications");

                Directory.CreateDirectory(appsDir);
                string desktopPath = Path.Combine(appsDir, DESKTOP_FILE_NAME);

                string content = $"""
                    [Desktop Entry]
                    Type=Application
                    Name=PDFushion
                    Comment=Просмотр и обработка PDF
                    Exec="{exePath}" %f
                    Icon=application-pdf
                    Terminal=false
                    Categories=Office;Viewer;
                    MimeType=application/pdf;
                    """;

                await File.WriteAllTextAsync(desktopPath, content, Encoding.UTF8);
                
                await RunProcessAsync("update-desktop-database", appsDir);
            }
            catch (Exception ex)
            {
                string message = $"[LinuxPdfAssociation] Register failed: {ex.Message}";

                await MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
            }
        }

        public async Task<bool> RequestDefaultAsync(string? samplePdfPath = null)
        {
            if (!OperatingSystem.IsLinux())
            {
                return false;
            }

            try
            {
                // xdg-mime default <desktop-file> application/pdf
                int exitCode = await RunProcessAsync(
                    "xdg-mime",
                    $"default {DESKTOP_FILE_NAME} application/pdf");

                return exitCode == 0;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[LinuxPdfAssociation] xdg-mime failed: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> IsDefaultAsync()
        {
            if (!OperatingSystem.IsLinux())
            {
                return false;
            }

            try
            {
                string output = await RunProcessWithOutputAsync(
                    "xdg-mime",
                    "query default application/pdf");

                return output.Trim().Equals(DESKTOP_FILE_NAME, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static async Task<int> RunProcessAsync(string fileName, string arguments)
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                });

                if (proc == null)
                {
                    return -1;
                }

                await proc.WaitForExitAsync();
                return proc.ExitCode;
            }
            catch
            {
                return -1;
            }
        }

        private static async Task<string> RunProcessWithOutputAsync(string fileName, string arguments)
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                });

                if (proc == null)
                {
                    return string.Empty;
                }

                string output = await proc.StandardOutput.ReadToEndAsync();
                await proc.WaitForExitAsync();
                return output;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}