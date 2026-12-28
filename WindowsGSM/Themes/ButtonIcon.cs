// Made by PapaGordon
using System.Windows;
using System.Windows.Media;

namespace WindowsGSM.Themes
{
    /// <summary>The icon in front of the text of a Home.Button.</summary>
    public static class ButtonIcon
    {
        public static readonly DependencyProperty DataProperty =
            DependencyProperty.RegisterAttached("Data", typeof(Geometry), typeof(ButtonIcon));

        public static Geometry GetData(DependencyObject element) => (Geometry)element.GetValue(DataProperty);

        public static void SetData(DependencyObject element, Geometry value) => element.SetValue(DataProperty, value);
    }
}
