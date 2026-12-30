// Made by PapaGordon
using System.Windows;
using System.Windows.Controls;

namespace WindowsGSM.Functions
{
    public static class DialogLook
    {
        private static readonly string[] ButtonStyles =
        {
            "MahApps.Styles.Button.Dialogs",
            "MahApps.Styles.Button.Dialogs.Accent",
            "MahApps.Styles.Button.Dialogs.AccentHighlight"
        };

        // Question buttons only have 5 pixels of room at the sides, a label like "Stop and close" touches the border.
        // Same styles with more room, for MetroDialogSettings.CustomResourceDictionary.
        public static ResourceDictionary WideButtons(FrameworkElement owner)
        {
            var resources = new ResourceDictionary();
            foreach (string key in ButtonStyles)
            {
                if (owner.TryFindResource(key) is Style original)
                {
                    var style = new Style(typeof(Button), original);
                    style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 6, 14, 6)));
                    resources[key] = style;
                }
            }
            return resources;
        }
    }
}
