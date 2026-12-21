using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace PDF_reader.ViewModels
{
    public partial class PageThumbnailViewModel : ObservableObject, IDisposable
    {
        public int Index { get; }
        public string DisplayIndex => (Index + 1).ToString();

        private Bitmap? _image;
        public Bitmap? Image
        {
            get => _image;
            set
            {
                if (ReferenceEquals(_image, value))
                {
                    return;
                }

                Bitmap? old = _image;
                if (SetProperty(ref _image, value))
                {
                    old?.Dispose();
                }
            }
        }

        private bool _isRendered;
        public bool IsRendered
        {
            get => _isRendered;
            set => SetProperty(ref _isRendered, value);
        }

        public PageThumbnailViewModel(int index)
        {
            Index = index;
        }

        public void Dispose()
        {
            if (_image != null)
            {
                _image.Dispose();
                _image = null;
            }
            IsRendered = false;
        }
    }
}