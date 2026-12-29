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

        /// <summary>
        /// The buttons of a question come with 5 pixels of room at the sides, so a label like "Stop and close" touches the border.
        /// Returns the same styles with more room, for MetroDialogSettings.CustomResourceDictionary.
        /// </summary>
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
