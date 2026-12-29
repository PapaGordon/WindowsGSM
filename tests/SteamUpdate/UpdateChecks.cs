// Made by PapaGordon
using System;
using System.IO;
using WindowsGSM.Installer;

internal static class UpdateChecks
{
    private static int passed;
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        passed++;
        Console.WriteLine("PASS " + message);
    }

    private static string Manifest(int state, int result, string build, string target, long downloaded = 0) =>
        "\"AppState\"\n{\n\t\"appid\"\t\t\"4020\"\n\t\"StateFlags\"\t\t\"" + state + "\"\n\t\"buildid\"\t\t\"" + build + "\"\n\t\"UpdateResult\"\t\t\"" + result
        + "\"\n\t\"BytesToDownload\"\t\t\"0\"\n\t\"BytesDownloaded\"\t\t\"" + downloaded + "\"\n\t\"TargetBuildID\"\t\t\"" + target + "\"\n}\n";

    private static void Main()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "update-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(root, "steamapps", "appmanifest_4020.acf");
        string old = path + ".old";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var manifest = new SteamAppManifest(root, "4020");
        try
        {
            Check(manifest.GetUpdateError() == null && !manifest.RetireIfStuck(), "A missing manifest is not reported as a failed update");

            string current = Manifest(4, 0, "27128718", "27128718", 3565927264);
            File.WriteAllText(path, current);
            Check(manifest.GetUpdateError() == null, "A finished update counts as updated");
            Check(!manifest.RetireIfStuck() && File.Exists(path), "A finished update keeps its manifest");

            // Values from a Garry's Mod server that stayed on an old build.
            string stuck = Manifest(6, 6, "23150012", "27128718");
            File.WriteAllText(path, stuck);
            string error = manifest.GetUpdateError();
            Check(error != null && error.Contains("23150012") && error.Contains("27128718") && error.Contains("Check and repair files"), "A stuck update is an error that names both builds and the way out");

            File.WriteAllText(path, Manifest(6, 8, "23150012", "27128718"));
            Check(manifest.GetUpdateError() != null && !manifest.RetireIfStuck(), "Other errors are reported without touching the manifest");
            File.WriteAllText(path, Manifest(1026, 0, "0", "27128718"));
            Check(manifest.GetUpdateError() != null && !manifest.RetireIfStuck(), "An unfinished first install is reported and left alone");

            File.WriteAllText(path, stuck);
            Check(manifest.RetireIfStuck() && !File.Exists(path) && File.ReadAllText(old) == stuck, "The repair sets the old manifest aside");
            manifest.FinishRepair();
            Check(File.ReadAllText(path) == stuck && !File.Exists(old), "The old manifest comes back when SteamCMD wrote none");

            manifest.RetireIfStuck();
            File.WriteAllText(path, Manifest(2, 6, "0", "27128718"));
            manifest.FinishRepair();
            Check(File.ReadAllText(path) == stuck && !File.Exists(old), "The old manifest comes back when nothing was downloaded");

            manifest.RetireIfStuck();
            string partial = Manifest(1026, 6, "0", "27128718", 1000);
            File.WriteAllText(path, partial);
            manifest.FinishRepair();
            Check(File.ReadAllText(path) == partial && !File.Exists(old), "A started download keeps its new manifest");

            File.WriteAllText(path, stuck);
            manifest.RetireIfStuck();
            File.WriteAllText(path, current);
            manifest.FinishRepair();
            Check(File.ReadAllText(path) == current && !File.Exists(old), "A successful repair removes the old manifest");

            Check(SteamAppManifest.For("1", new object()) == null, "Servers without a Steam app are skipped");
            Check(SteamAppManifest.For("1", new FieldServer()) != null && SteamAppManifest.For("1", new PropertyServer()) != null, "The app ID is found as a field and as a property");
            Console.WriteLine(passed + " checks passed");
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class FieldServer { public string AppId = "4020"; }
    private sealed class PropertyServer { public string AppId => "4020"; }
}
