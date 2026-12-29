// Made by PapaGordon
using MahApps.Metro.Controls;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Moves the window when its title bar is dragged.
    /// MahApps does that itself, but it asks WPF for the window handle through a private member ("CriticalHandle")
    /// that .NET 10 no longer has. It then sends the drag to no window at all, and the window stays where it is.
    /// This sends the same message to the real handle. On a .NET that still has the member, nothing is attached.
    /// </summary>
    internal static class WindowMover
    {
        private const uint WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public static readonly bool Needed = typeof(Window).GetProperty("CriticalHandle", BindingFlags.Instance | BindingFlags.NonPublic) == null;

        // A template can be applied more than once, each part is only attached once
        private static readonly ConditionalWeakTable<object, object> Attached = new ConditionalWeakTable<object, object>();

        /// <summary>
        /// Every window of the program calls this from OnApplyTemplate: the parts that MahApps lets the user drag it by,
        /// and the headers of its panels.
        /// </summary>
        public static void AttachWindow(MetroWindow window)
        {
            if (!Needed || window?.Template == null) { return; }

            foreach (string name in new[] { "PART_WindowTitleThumb", "PART_TitleBar", "PART_FlyoutModalDragMoveThumb" })
            {
                Attach(window, window.Template.FindName(name, window), () => true);
            }

            if (window.Flyouts == null) { return; }
            foreach (object item in window.Flyouts.Items)
            {
                if (item is Flyout flyout) { AttachHeader(window, flyout); }
            }
        }

        /// <summary>The header of a panel moves the window too, except for a panel at the bottom.</summary>
        public static void AttachHeader(MetroWindow window, Flyout flyout)
        {
            if (!Needed || flyout == null) { return; }

            RoutedEventHandler attach = (sender, e) =>
            {
                Attach(window, flyout.Template?.FindName("PART_Header", flyout), () => flyout.Position != Position.Bottom);
            };
            flyout.Loaded += attach;
            if (flyout.IsLoaded) { attach(flyout, null); }
        }

        private static void Attach(MetroWindow window, object part, Func<bool> allowed)
        {
            if (!Needed || part == null || Attached.TryGetValue(part, out _)) { return; }

            // Where the mouse went down: measured from the top of the part, and on the screen
            double pressedAt = 0;
            Point pressedOn = new Point();
            DragStartedEventHandler onStart = (sender, e) =>
            {
                pressedAt = e.VerticalOffset;
                pressedOn = window.PointToScreen(Mouse.GetPosition(window));
            };
            DragDeltaEventHandler onDrag = (sender, e) =>
            {
                if (allowed()) { Move(window, pressedAt, pressedOn, e); }
            };

            if (part is IMetroThumb metroThumb) { metroThumb.DragStarted += onStart; metroThumb.DragDelta += onDrag; }
            else if (part is Thumb thumb) { thumb.DragStarted += onStart; thumb.DragDelta += onDrag; }
            else { return; }

            Attached.Add(part, null);
        }

        private static void Move(MetroWindow window, double pressedAt, Point pressedOn, DragDeltaEventArgs e)
        {
            if (!window.IsWindowDraggable || (Math.Abs(e.HorizontalChange) <= 2 && Math.Abs(e.VerticalChange) <= 2)) { return; }

            // A maximized window is only taken along by its title bar. What counts is where the mouse went down:
            // MahApps looks where the mouse is by now, and a quick pull has left the title bar before the window reacts.
            bool maximized = window.WindowState == WindowState.Maximized;
            if (maximized && !StartsOnTitleBar(pressedAt, window.TitleBarHeight)) { return; }

            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) { return; }

            ReleaseCapture();
            // Windows keeps the point it is given under the mouse. For a maximized window that is the point on the title bar
            // where the mouse went down, so the title bar comes to the mouse however far that has gone by now.
            Point at = maximized ? pressedOn : window.PointToScreen(Mouse.GetPosition(window));
            SendMessage(handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, ScreenPoint((int)at.X, (int)at.Y));
        }

        public static bool StartsOnTitleBar(double pressedAt, int titleBarHeight)
        {
            return titleBarHeight > 0 && pressedAt <= titleBarHeight;
        }

        /// <summary>X in the low word, Y in the high word. Left of or above the main screen both are negative.</summary>
        public static IntPtr ScreenPoint(int x, int y)
        {
            return (IntPtr)((y << 16) | (x & 0xFFFF));
        }
    }
}
