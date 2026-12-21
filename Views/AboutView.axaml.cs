using Avalonia.Controls;
using Avalonia.Input;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using System;
using System.Diagnostics;

namespace PDF_reader.Views
{
    public partial class AboutView : UserControl
    {
        public AboutView()
        {
            InitializeComponent();
        }

        private async void OpenLink(object? sender, PointerPressedEventArgs e)
        {
            if (sender is TextBlock textBlock && textBlock.Tag is string url)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    var box = MessageBoxManager.GetMessageBoxStandard(
                        "Ошибка",
                        $"Не удалось открыть ссылку. Возможно, браузер по умолчанию не найден.\n\nДетали: {ex.Message}",
                        ButtonEnum.Ok,
                        Icon.Error);

                    var window = TopLevel.GetTopLevel(this) as Window;
                    if (window != null)
                    {
                        await box.ShowWindowDialogAsync(window);
                    }
                    else
                    {
                        await box.ShowAsync();
                    }
                }
                e.Handled = true;
            }
        }
    }
}