// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WindowsGSM.Functions;

// Schreibt viel Ausgabe in die Konsole und prüft, ob die Ansicht unten bleibt oder dort, wo man hingescrollt hat
static class ConsoleViewChecks
{
    static int _failed;
    static int _number;
    static readonly Random _random = new Random(1);

    [STAThread]
    static int Main()
    {
        CheckLines();

        TextBox box = OpenWindow(out Window window);
        OldWay(box, "calm", true, true);
        OldWay(box, "busy", true, false);
        OldWay(box, "auto scroll off", false, true);

        var view = new ConsoleView(box);
        var server = new ConsoleLines();
        int away = 0;
        for (int round = 0; round < 300; round++)
        {
            Write(server, _random.Next(1, 12));
            view.Show(server, true);
            Wait();
            if (!AtBottom(box)) away++;
        }
        Check(away == 0, $"moves along with {_number} lines of output (not at the bottom after {away} of 300 updates)");
        Check(box.Text.EndsWith(server[server.Count - 1]), "the last line is shown");
        Check(box.LineCount > 0 && box.Text.Split('\n').Length <= ConsoleLines.MaxLines + 100, "old lines are removed");

        box.ScrollToVerticalOffset(box.VerticalOffset - 600);
        Wait();
        string reading = FirstLine(box);
        int moved = 0;
        for (int round = 0; round < 25; round++)
        {
            Write(server, 10);
            view.Show(server, true);
            Wait();
            if (FirstLine(box) != reading) moved++;
        }
        Check(moved == 0, $"after scrolling up the view stays at the same line, also while old lines are removed (moved in {moved} of 25 updates)");

        box.ScrollToEnd();
        Wait();
        away = 0;
        for (int round = 0; round < 30; round++)
        {
            Write(server, 7);
            view.Show(server, true);
            Wait();
            if (!AtBottom(box)) away++;
        }
        Check(away == 0, "back at the bottom it moves along again");

        window.Height = 300;
        Wait();
        Write(server, 3); view.Show(server, true); Wait();
        Check(AtBottom(box), "stays at the bottom when the window gets smaller");
        window.Width = 500;
        Wait();
        Write(server, 3); view.Show(server, true); Wait();
        Check(AtBottom(box), "stays at the bottom when long lines wrap");

        var other = new ConsoleLines();
        Write(other, 300);
        view.Show(other, true); Wait();
        Check(AtBottom(box) && box.Text == other.ToString(), "another server shows its own output from the end");
        view.Show(server, true); Wait();
        Check(AtBottom(box) && box.Text == server.ToString(), "back at the first server the end is shown");

        view.Show(server, false);
        box.ScrollToVerticalOffset(200); Wait();
        double offset = box.VerticalOffset;
        Write(server, 40); view.Show(server, false); Wait();
        Check(Math.Abs(box.VerticalOffset - offset) < 1, "with auto scroll off the view does not move");
        view.Show(server, true); Wait();
        Check(AtBottom(box), "turning auto scroll on goes to the end");

        server.Clear(); view.Show(server, true); Wait();
        Check(box.Text.Length == 0, "Clear empties the view");
        Write(server, 2); view.Show(server, true); Wait();
        Check(box.Text == server.ToString(), "output after Clear is shown");

        window.Close();
        Console.WriteLine(_failed == 0 ? "All checks passed" : _failed + " checks failed");
        return _failed == 0 ? 0 : 1;
    }

    static void CheckLines()
    {
        var lines = new ConsoleLines();
        long next = 0;
        for (int i = 0; i < 700; i++) lines.Add(i.ToString());
        List<string> read = lines.ReadFrom(ref next);
        Check(read.Count == 500 && read[0] == "200" && read[499] == "699", "keeps the newest 500 lines");
        Check(lines.ReadFrom(ref next).Count == 0, "nothing new, nothing read");
        lines.Add("700"); lines.Add("700");
        Check(string.Join(",", lines.ReadFrom(ref next)) == "700,700", "reads only what is new");
        lines.Clear(); lines.Add("after");
        Check(lines.ReadFrom(ref next).Single() == "after", "reads on after Clear");
    }

    // How the console was filled up to 1.25.4.16. Only reported, as a comparison.
    static void OldWay(TextBox box, string name, bool autoScroll, bool calm)
    {
        var server = new ConsoleLines();
        int away = 0, top = 0;
        for (int round = 0; round < 150; round++)
        {
            Write(server, _random.Next(1, 12));
            string text = server.ToString();
            if (text.Length != box.Text.Length && text != box.Text)
            {
                box.Text = text;
                if (autoScroll) box.ScrollToEnd();
            }
            if (calm) Wait(); else Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);
            if (!AtBottom(box)) away++;
            if (box.VerticalOffset < 1 && box.ExtentHeight > box.ViewportHeight * 2) top++;
        }
        Console.WriteLine($"NOTE old way, {name}: not at the bottom after {away} of 150 updates, at the very top after {top}");
        box.Clear();
        _number = 0;
    }

    static TextBox OpenWindow(out Window window)
    {
        // The same settings as the console in MainWindow.xaml
        var box = new TextBox
        {
            FontFamily = new FontFamily("Consolas"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            IsReadOnly = true,
            Padding = new Thickness(8, 4, 0, 4),
            BorderThickness = new Thickness(0),
            TextWrapping = TextWrapping.Wrap
        };
        window = new Window { Width = 900, Height = 500, Content = box, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        return box;
    }

    static void Write(ConsoleLines server, int count)
    {
        for (int i = 0; i < count; i++)
        {
            server.Add($"[{++_number}] " + new string('x', _random.Next(5, _random.Next(20) == 0 ? 900 : 120)));
        }
    }

    static bool AtBottom(TextBox box) => box.VerticalOffset + box.ViewportHeight >= box.ExtentHeight - 2;

    static string FirstLine(TextBox box)
    {
        int index = box.GetCharacterIndexFromLineIndex(box.GetFirstVisibleLineIndex());
        int start = index == 0 ? 0 : box.Text.LastIndexOf('\n', index - 1) + 1;
        return box.Text.Substring(start, box.Text.IndexOf(']', start) - start);
    }

    // Lets the window lay out and draw, including the background work of the text box
    static void Wait() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + text);
        if (!ok) _failed++;
    }
}
