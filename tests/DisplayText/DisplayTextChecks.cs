using System;
using WindowsGSM.Functions;

// The texts of the main view: uptime, game name, restart schedule
static class DisplayTextChecks
{
    static int _failed;

    static int Main()
    {
        Same(DisplayText.Uptime(TimeSpan.FromSeconds(42)), "42 s");
        Same(DisplayText.Uptime(TimeSpan.FromSeconds(-3)), "0 s");
        Same(DisplayText.Uptime(new TimeSpan(0, 33, 59)), "33 min");
        Same(DisplayText.Uptime(new TimeSpan(10, 23, 0)), "10 h 23 min");
        Same(DisplayText.Uptime(new TimeSpan(3, 4, 59, 0)), "3 d 4 h");

        Same(DisplayText.Game("DayZ Dedicated Server"), "DayZ");
        Same(DisplayText.Game("Rust Dedicated Server [RUST.cs]"), "Rust");
        Same(DisplayText.Game("Minecraft: Java Edition Server"), "Minecraft: Java Edition Server");
        Same(DisplayText.Game(null), "");

        Same(DisplayText.Command("say Restart in 5 minutes"), "say Restart in 5 minutes");
        Same(DisplayText.Command("rcon_password abc"), "rcon_password ***");
        Same(DisplayText.Command("rcon_password=abc"), "rcon_password ***");
        Same(DisplayText.Command("sv_password \"my secret 1\""), "sv_password ***");
        Same(DisplayText.Command("setpassword \"Alex\" \"abc\""), "setpassword ***");
        Same(DisplayText.Command("adduser Alex abc"), "adduser ***");
        Same(DisplayText.Command("#login abc"), "#login ***");
        Same(DisplayText.Command("curl -H \"Authorization: Bearer abc\""), "curl ***");
        Same(DisplayText.Command("tool.exe -pw abc"), "tool.exe ***");
        Same(DisplayText.Command("\"password\" abc"), "***");
        Same(DisplayText.Command("login"), "login");
        Same(DisplayText.Command(null), "");

        Same(DisplayText.Schedule(""), "No schedule set");
        Same(DisplayText.Schedule("every day"), "Not a valid schedule");
        Same(DisplayText.Schedule("0 */8 * * *"), "Every 8 hours");
        Same(DisplayText.Schedule("0 */1 * * *"), "Every hour");
        Same(DisplayText.Schedule("0 * * * *"), "Every hour");
        Same(DisplayText.Schedule("*/30 * * * *"), "Every 30 minutes");
        Same(DisplayText.Schedule("0 6 * * *"), "Every day at 6:00 AM");
        Same(DisplayText.Schedule("30 0,12 * * *"), "Every day at 12:30 AM and 12:30 PM");
        Same(DisplayText.Schedule("0 0,8,16 * * *"), "Every day at 12:00 AM, 8:00 AM and 4:00 PM");
        Same(DisplayText.Schedule("0 5 * * 1"), "Every Monday at 5:00 AM");

        // not even, or not sayable in one sentence: better claim nothing
        Same(DisplayText.Schedule("0 */7 * * *"), "Custom schedule");
        Same(DisplayText.Schedule("*/45 * * * *"), "Custom schedule");
        Same(DisplayText.Schedule("15 */8 * * *"), "Custom schedule");
        Same(DisplayText.Schedule("0 6 1 * *"), "Custom schedule");
        Same(DisplayText.Schedule("0 0,6,12,18 * * *"), "Custom schedule");
        Same(DisplayText.Schedule("0 8-20 * * *"), "Custom schedule");

        Same(DisplayText.NextRun("0 */8 * * *", new DateTime(2026, 12, 28, 18, 24, 0)), "Tue, Dec 29, 12:00 AM");
        Same(DisplayText.NextRun("broken", DateTime.Now), "");

        Console.WriteLine(_failed == 0 ? "All display text checks passed." : _failed + " display text checks failed.");
        return _failed;
    }

    static void Same(string actual, string expected)
    {
        if (actual == expected) { Console.WriteLine("PASS " + expected); return; }
        _failed++;
        Console.WriteLine("FAIL expected \"" + expected + "\", got \"" + actual + "\"");
    }
}
