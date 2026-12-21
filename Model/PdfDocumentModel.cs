using MsBox.Avalonia;
using System;
using System.IO;

namespace PDF_reader.Model
{
    public class PdfDocumentModel
    {
        public string FilePath { get; }
        public int PageCount { get; }
        public bool HasPages => PageCount > 0;

        public string DisplayName => Path.GetFileName(FilePath);
        public bool IsDeletable { get; set; } = true;
        private const string FILE_FORMAT = "pdf";

        public PdfDocumentModel(string filePath, int pageCount)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                string message = $"Путь к файлу не может быть пустым:, {nameof(filePath)} ";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                throw new ArgumentException("Путь к файлу не может быть пустым.", nameof(filePath));
            }

            if (pageCount < 0)
            {
                string message = $"{nameof(pageCount)}, Количество страниц не может быть отрицательным.";
                MessageBoxManager.GetMessageBoxStandard("Ошибка!", message, MsBox.Avalonia.Enums.ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowAsync();
                throw new ArgumentOutOfRangeException(nameof(pageCount), "Количество страниц не может быть отрицательным.");
            }

            FilePath = filePath;
            PageCount = pageCount;
        }

        public static bool IsPdfFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            if (!File.Exists(path))
            {
                return false;
            }
            
            return path.EndsWith($".{FILE_FORMAT}", StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString() => $"{Path.GetFileName(FilePath)} ({PageCount} стр.)";
    }
}