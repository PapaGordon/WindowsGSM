// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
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

        TextEditor box = OpenWindow(out Window window);

        var view = new ConsoleView(box);
        var server = new ConsoleLines();
        int away = 0;
        for (int round = 0; round < 300; round++)
        {
            Write(server, _random.Next(1, 12));
            view.Show(server, true);
            Wait();
            if (!AtBottom(box)) { away++; Note(box, view, "round " + round); }
        }
        Check(away == 0, $"moves along with {_number} lines of output (not at the bottom after {away} of 300 updates)");
        Check(box.Text.EndsWith(server[server.Count - 1]), "the last line is shown");
        Check(box.Document.LineCount > 0 && box.Document.LineCount <= ConsoleLines.MaxLines + 100, "old lines are removed");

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

        Note(box, view, "before going back to the end");
        box.ScrollToEnd();
        Wait();
        Note(box, view, "after going back to the end");
        away = 0;
        for (int round = 0; round < 30; round++)
        {
            Write(server, 7);
            view.Show(server, true);
            Wait();
            if (!AtBottom(box)) away++;
        }
        Check(away == 0, "back at the bottom it moves along again");

        // The same with the mouse wheel: one turn up, the view stays; turned back down, it moves along
        Wheel(box, 120);
        Wait();
        reading = FirstLine(box);
        bool left = !AtBottom(box);
        moved = 0;
        for (int round = 0; round < 10; round++)
        {
            Write(server, 6);
            view.Show(server, true);
            Wait();
            if (FirstLine(box) != reading) moved++;
        }
        Check(left && moved == 0 && !view.Follows, $"one turn of the mouse wheel up and the view stays where it is (moved in {moved} of 10 updates)");
        if (!left || moved != 0) Note(box, view, "after the wheel went up");
        for (int turn = 0; turn < 60 && !AtBottom(box); turn++) { Wheel(box, -120); Wait(); }
        away = 0;
        for (int round = 0; round < 10; round++)
        {
            Write(server, 6);
            view.Show(server, true);
            Wait();
            if (!AtBottom(box)) { away++; Note(box, view, "wheel round " + round); }
        }
        Check(away == 0, "turned back down to the end it moves along again");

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
        Check(AtBottom(box) && box.Text == Text(other), "another server shows its own output from the end");
        view.Show(server, true); Wait();
        Check(AtBottom(box) && box.Text == Text(server), "back at the first server the end is shown");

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
        Check(box.Text == Text(server), "output after Clear is shown");

        CheckKinds(box, view);
        CheckSelection(box, view);
        CheckFlood(box, view);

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

    // Only one kind of line, only lines with a text, and both together
    static void CheckKinds(TextEditor box, ConsoleView view)
    {
        var server = new ConsoleLines();
        string[] lines =
        {
            "Server is starting",
            "ERROR: could not load the map",
            "Warning: the config has an unknown key",
            "Player Anna joined the game",
            "Listening on port 27015",
            "java.lang.IllegalStateException: Needle is gone",
            "\tat net.example.World.tick(World.java:12)",
            "Saved the world, needle and all",
        };
        foreach (string line in lines) server.Add(line);

        view.Show(server, true); Wait();
        Check(box.Document.LineCount == lines.Length && !view.IsFiltered, "all lines are shown without a filter");
        Check(server.Errors == 2 && server.Warnings == 1, $"two errors and one warning are counted, the frame of the stack trace is no error of its own (errors {server.Errors}, warnings {server.Warnings})");

        view.Filter = ConsoleKind.Error; view.Show(server, true); Wait();
        Check(box.Text == "ERROR: could not load the map\njava.lang.IllegalStateException: Needle is gone\n\tat net.example.World.tick(World.java:12)" && view.IsFiltered, "Errors shows the errors with the frames below them");
        view.Filter = ConsoleKind.Warning; view.Show(server, true); Wait();
        Check(box.Text == "Warning: the config has an unknown key", "Warnings shows the warning");
        view.Filter = ConsoleKind.Player; view.Show(server, true); Wait();
        Check(box.Text == "Player Anna joined the game", "Players shows who joined");
        view.Filter = ConsoleKind.Network; view.Show(server, true); Wait();
        Check(box.Text == "Listening on port 27015", "Network shows the port");

        view.Filter = ConsoleKind.Other; view.Search = "NEEDLE"; view.Show(server, true); Wait();
        Check(box.Document.LineCount == 2 && box.Text.StartsWith("java.lang") && box.Text.EndsWith("needle and all"), "the search finds a text in any case");
        view.Filter = ConsoleKind.Error; view.Show(server, true); Wait();
        Check(box.Text == "java.lang.IllegalStateException: Needle is gone", "kind and search together");
        view.Search = "nothing like this"; view.Show(server, true); Wait();
        Check(view.IsEmpty && view.IsFiltered, "a search that finds nothing leaves the view empty");

        server.Add("ERROR: nothing like this ever happened"); view.Show(server, true); Wait();
        Check(box.Text == "ERROR: nothing like this ever happened", "a new line that fits shows up while the search is on");

        view.Search = ""; view.Filter = ConsoleKind.Other; view.Show(server, true); Wait();
        Check(box.Document.LineCount == lines.Length + 1 && !view.IsFiltered, "without filter and search everything is back");

        // The errors stay readable when the console has moved on
        for (int i = 0; i < 2000; i++) server.Add("Tick " + i);
        view.Filter = ConsoleKind.Error; view.Show(server, true); Wait();
        Check(box.Document.LineCount == 4 && box.Text.StartsWith("ERROR: could not load the map"), "after 2,000 other lines the errors are still there");
        view.Filter = ConsoleKind.Other; view.Show(server, true); Wait();
    }

    // What is marked stays marked while lines come in, and Copy gives the marked text
    static void CheckSelection(TextEditor box, ConsoleView view)
    {
        var server = new ConsoleLines();
        for (int i = 0; i < 300; i++) server.Add("Line number " + i);
        view.Show(server, true); Wait();

        const string marked = "Line number 250\nLine number 251";
        box.Select(box.Text.IndexOf(marked, StringComparison.Ordinal), marked.Length);
        bool selected = box.SelectedText == marked;
        for (int i = 300; i < 560; i++) { server.Add("Line number " + i); if (i % 25 == 0) { view.Show(server, true); Wait(); } }
        view.Show(server, true); Wait();
        Check(selected && box.SelectedText == marked, "marked text stays marked while new lines come in");

        // Past 600 lines the oldest are cut off at the top
        for (int i = 560; i < 620; i++) server.Add("Line number " + i);
        view.Show(server, true); Wait();
        Check(box.Document.LineCount == ConsoleLines.MaxLines && box.SelectedText == marked, $"and while old lines are removed above it ({box.Document.LineCount} lines left)");

        string copied;
        try
        {
            box.Copy();
            copied = Clipboard.GetText();
        }
        catch (Exception e)
        {
            copied = e.GetType().Name + ": " + e.Message;
        }
        Check(copied == "Line number 250" + Environment.NewLine + "Line number 251", "Copy puts the marked lines on the clipboard" + (copied.StartsWith("Line number 250") ? "" : " (got: " + copied + ")"));
        box.Select(0, 0);
    }

    // As much as DayZ writes while it starts: 20,000 lines in bursts of 200
    static void CheckFlood(TextEditor box, ConsoleView view)
    {
        var server = new ConsoleLines();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double longest = 0;
        for (int burst = 0; burst < 100; burst++)
        {
            for (int i = 0; i < 200; i++)
            {
                int n = burst * 200 + i;
                server.Add(n % 40 == 0 ? "SCRIPT (E): NULL pointer to instance " + n : n % 15 == 0 ? "Warning: slow frame " + n : "12:00:00 Item spawned at 1234.5, 67.8, 910.1 number " + n);
            }
            double before = clock.Elapsed.TotalMilliseconds;
            view.Show(server, true);
            Wait();
            longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds - before);
        }
        double each = clock.Elapsed.TotalMilliseconds / 100;
        Console.WriteLine($"NOTE 20,000 lines in 100 updates: {each:0.0} ms per update with layout and drawing, the longest {longest:0.0} ms");
        Check(each < 100, $"the view keeps up with a flood of lines ({each:0.0} ms per update, WindowsGSM updates every 100 ms)");
        Check(AtBottom(box) && box.Text.EndsWith("number 19999"), "and is at the last line afterwards");
    }

    static TextEditor OpenWindow(out Window window)
    {
        // The same settings as the console in MainWindow.xaml
        var box = new TextEditor
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 14,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Background = new SolidColorBrush(Color.FromRgb(0x0C, 0x0C, 0x0D)),
            IsReadOnly = true,
            Padding = new Thickness(2, 4, 0, 4),
            BorderThickness = new Thickness(0),
            WordWrap = true,
            ShowLineNumbers = false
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

    // A turn of the mouse wheel over the console, as the window gets it from the mouse
    static void Wheel(TextEditor box, int delta)
    {
        foreach (RoutedEvent kind in new[] { UIElement.PreviewMouseWheelEvent, UIElement.MouseWheelEvent })
        {
            box.TextArea.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = kind });
        }
    }

    static int _notes;

    // Where the view stands, for a check that failed
    static void Note(TextEditor box, ConsoleView view, string when)
    {
        if (++_notes > 24) return;
        var text = box.TextArea.TextView;
        Console.WriteLine($"NOTE {when}: follows {view.Follows}, text itself {text.VerticalOffset:0.0} + {text.ActualHeight:0.0} of {text.DocumentHeight:0.0}, offset {box.VerticalOffset:0.0}, viewport {box.ViewportHeight:0.0}, extent {box.ExtentHeight:0.0}, {box.Document.LineCount} lines, written {_number}, last stop: {view.LastStop}");
        Detail(box);
    }

    static int _details;

    // The last lines as the text box keeps them, and which way of scrolling reaches the end
    static void Detail(TextEditor box)
    {
        if (++_details > 3) return;
        var text = box.TextArea.TextView;
        var document = box.Document;
        Console.WriteLine($"NOTE   row height {text.DefaultLineHeight:0.00}, width {text.ActualWidth:0.0}, lines in view {text.VisualLines.Count}");
        foreach (var line in text.VisualLines.Skip(Math.Max(0, text.VisualLines.Count - 4)))
        {
            Console.WriteLine($"NOTE   in view: line {line.FirstDocumentLine.LineNumber}, {line.FirstDocumentLine.Length} characters, top {line.VisualTop:0.0}, height {line.Height:0.0}, rows {line.TextLines.Count}");
        }
        for (int n = Math.Max(1, document.LineCount - 3); n <= document.LineCount; n++)
        {
            double top = text.GetVisualTopByDocumentLine(n);
            double next = n < document.LineCount ? text.GetVisualTopByDocumentLine(n + 1) : text.DocumentHeight;
            Console.WriteLine($"NOTE   kept: line {n}, {document.GetLineByNumber(n).Length} characters, top {top:0.0}, height {next - top:0.0}");
        }
        box.ScrollToEnd(); box.UpdateLayout();
        Console.WriteLine($"NOTE   after ScrollToEnd: {text.VerticalOffset:0.0} + {text.ActualHeight:0.0} of {text.DocumentHeight:0.0}");
        box.ScrollToVerticalOffset(text.DocumentHeight); box.UpdateLayout();
        Console.WriteLine($"NOTE   after ScrollToVerticalOffset(height): {text.VerticalOffset:0.0} + {text.ActualHeight:0.0} of {text.DocumentHeight:0.0}");
        box.ScrollToVerticalOffset(text.DocumentHeight - text.ActualHeight); box.UpdateLayout();
        Console.WriteLine($"NOTE   after ScrollToVerticalOffset(height - view): {text.VerticalOffset:0.0} + {text.ActualHeight:0.0} of {text.DocumentHeight:0.0}");
        foreach (var line in text.VisualLines.Skip(Math.Max(0, text.VisualLines.Count - 2)))
        {
            Console.WriteLine($"NOTE   then in view: line {line.FirstDocumentLine.LineNumber}, top {line.VisualTop:0.0}, height {line.Height:0.0}, rows {line.TextLines.Count}");
        }
    }

    static bool AtBottom(TextEditor box) => box.VerticalOffset + box.ViewportHeight >= box.ExtentHeight - 2;

    // The view keeps one console line in one line of its own
    static string Text(ConsoleLines lines) => lines.ToString().Replace("\r", "");

    // The number in front of the console line at the top of the view
    static string FirstLine(TextEditor box)
    {
        var line = box.TextArea.TextView.GetDocumentLineByVisualTop(box.VerticalOffset);
        string text = box.Document.GetText(line);
        return text.Substring(0, text.IndexOf(']'));
    }

    // Lets the window lay out and draw, including the background work of the text box
    static void Wait() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + text);
        if (!ok) _failed++;
    }
}
