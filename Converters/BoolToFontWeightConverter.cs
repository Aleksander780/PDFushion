using Avalonia.Data.Converters;
using Avalonia.Media;
using System;
using System.Globalization;

namespace PDF_reader.Converters
{
    public class BoolToFontWeightConverter : IValueConverter
    {
        public static readonly BoolToFontWeightConverter Instance = new();

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is bool b && b ? FontWeight.Bold : FontWeight.Normal;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is FontWeight w && w == FontWeight.Bold;
    }
}