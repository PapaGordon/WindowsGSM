# Console view checks

Run on Windows:

```powershell
dotnet run --project tests/ConsoleView/ConsoleViewChecks.csproj -c Release
```

The checks open a small window with the same text box as the console and write a few thousand lines into it. They check that the view moves along at the bottom, stays where you scrolled to, and that old lines are removed without a jump.
