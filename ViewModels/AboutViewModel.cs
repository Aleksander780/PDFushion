using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDF_reader.GeneratingPatterns;
using PDF_reader.Model;
using System;
using System.Collections.Generic;

namespace PDF_reader.ViewModels
{
    public partial class AboutViewModel : ViewModelBase
    {
        public string AppName => "PDFushion";

        public string Version => typeof(App).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";

        public string Description =>
            "Бесплатный и удобный инструмент для работы с PDF-файлами: просмотр, сжатие, " +
            "разбивка и объединение страниц.";

        public string LicenseText =>
            "Программа распространяется бесплатно и не может использоваться в коммерческих целях.";

        public string Copyright => "2026 BitSaber";

        public LinkItem DownloadsLink { get; } = new(
            title: "Скачать обновления",
            label: "Google Drive",
            url: "https://drive.google.com/drive/u/1/folders/1MSYd_kHrTa10f4vS-ODprVVTnLR7-zI3");

        public LinkItem SourceCodeLink { get; } = new(
            title: "Исходный код",
            label: "GitHub репозиторий",
            url: "https://github.com/Aleksander780/PDFushion.git");

        
        public IReadOnlyList<LibraryGroup> LibraryGroups { get; } = new List<LibraryGroup>
        {
            new("Основные", new[]
            {
                "Avalonia UI — кроссплатформенный UI-фреймворк",
                "iText7 — работа с PDF (пароли, слияние, разбиение)",
                "PDFtoImage — рендер PDF-страниц в изображения",
                "PdfiumViewer.Updated — печать PDF на Windows (через PDFium)",
                "SkiaSharp — поворот и обработка растровых изображений",
                "Docnet.Core — быстрое чтение PDF",
                "miPDFlib / miPDFlib.Rendering — сжатие и рендер PDF",
            }),
            new("Инфраструктура и UI", new[]
            {
                "CommunityToolkit.Mvvm — MVVM-паттерны и команды",
                "MsBox.Avalonia — диалоговые окна сообщений",
                "Avalonia.Themes.Fluent — тема оформления",
                "Avalonia.Fonts.Inter — шрифт по умолчанию",
            })
        };

        [RelayCommand]
        private void GoBack()
        {
            PagesNavigatorSingleton.Instance.GoBack();
        }
    }
}