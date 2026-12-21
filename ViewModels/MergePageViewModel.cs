using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.IO;

namespace PDF_reader.ViewModels
{
    public partial class MergePageViewModel : ObservableObject, IDisposable
    {
        public string SourceFilePath { get; }
        public int PageIndexInSource { get; }
        public int TotalPagesInSource { get; }
        public string SourceFileName => Path.GetFileName(SourceFilePath);

        [ObservableProperty] private int _displayIndex;
        [ObservableProperty] private Bitmap? _thumbnail;

        public MergePageViewModel(string sourcePath, int pageIndexInSource, int totalPagesInSource, int displayIndex)
        {
            SourceFilePath = sourcePath;
            PageIndexInSource = pageIndexInSource;
            TotalPagesInSource = totalPagesInSource;
            _displayIndex = displayIndex;
        }

        public void Dispose()
        {
            _thumbnail?.Dispose();
            _thumbnail = null;
        }
    }
}