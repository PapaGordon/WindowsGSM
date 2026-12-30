// Made by PapaGordon
using System;
using System.Globalization;
using System.Windows.Data;

namespace WindowsGSM.Themes
{
    // Room for the text next to a switch. MahApps lays the text out with unlimited width,
    // without this it's cut off at the edge instead of wrapping.
    public class SwitchTextWidth : IValueConverter
    {
        private const double SwitchWidth = 64;

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is double width ? Math.Max(0, width - SwitchWidth) : double.PositiveInfinity;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
