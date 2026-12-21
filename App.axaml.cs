using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Services;
using PDF_reader.ViewModels;
using PDF_reader.Views;
using System;
using System.IO;
using System.Linq;

namespace PDF_reader
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            try
            {
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    var settings = ServiceLocatorSingleton.Instance.GetService<SettingsService>();
                    settings.Load();

                    var mainWindow = new MainWindow
                    {
                        DataContext = PagesNavigatorSingleton.Instance
                    };
                    desktop.MainWindow = mainWindow;

                    var mainVm = ServiceLocatorSingleton.Instance.GetService<MainViewModel>();
                    PagesNavigatorSingleton.Instance.NavigateTo(mainVm);

                    string[] args = desktop.Args ?? Environment.GetCommandLineArgs().Skip(1).ToArray();
                    string? filePath = args
                        .Where(a => !string.IsNullOrWhiteSpace(a))
                        .FirstOrDefault(a => File.Exists(a));

                    if (!string.IsNullOrWhiteSpace(filePath) &&!PdfAssociationService.IsSamplePdf(filePath))
                    {
                        Dispatcher.UIThread.Post(async () =>
                        {
                            try
                            {
                                await mainVm.OpenFileFromCommandLineAsync(filePath);
                            }
                            catch (Exception ex)
                            {
                                LogError("OpenFileFromCommandLine", ex);
                            }
                        }, DispatcherPriority.Background);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("OnFrameworkInitializationCompleted", ex);
                throw;
            }

            base.OnFrameworkInitializationCompleted();
        }

        private static void LogError(string where, Exception ex)
        {
            try
            {
                string logPath = Path.Combine(Path.GetTempPath(), "pdfushion_startup.log");
                File.AppendAllText(logPath,$"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{where}] {ex}\n\n");
            }
            catch
            {
                // ignore
            }
        }
    }
}