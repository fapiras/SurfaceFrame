using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace SurfaceFrame;

internal sealed partial class InstallationMaintenance(LocalStorage storage)
{
    [GeneratedRegex(@"\A(?<version>\d+\.\d+\.\d+)(?:-[a-fA-F0-9]{32})?\z")]
    private static partial Regex FolderPattern();

    internal static Version? InstalledVersion(DirectoryInfo folder)
    {
        var match = FolderPattern().Match(folder.Name);
        if (!match.Success || !Version.TryParse(match.Groups["version"].Value, out var version) ||
            !folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
        foreach (var name in new[] { "SurfaceFrame.exe", "SurfaceFrame.dll", "coreclr.dll" })
        {
            var file = new FileInfo(Path.Combine(folder.FullName, name));
            if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
        }
        var info = FileVersionInfo.GetVersionInfo(Path.Combine(folder.FullName, "SurfaceFrame.exe"));
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) == version ? version : null;
    }

    internal static bool SafeTree(DirectoryInfo folder)
    {
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        foreach (var item in folder.EnumerateFileSystemInfos())
        {
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            if (item is DirectoryInfo child)
            {
                if (!SafeTree(child)) return false;
            }
            else if (item.Extension.ToLowerInvariant() is not (".dll" or ".pdb") &&
                item.Name.ToLowerInvariant() is not ("surfaceframe.exe" or "rclone.exe" or "gh.exe" or "createdump.exe" or
                    "surfaceframe.deps.json" or "surfaceframe.runtimeconfig.json" or "rclone-license.txt" or "github-cli-license.txt") &&
                !(item.Name.StartsWith("Microsoft.Web.WebView2.", StringComparison.OrdinalIgnoreCase) && item.Extension == ".xml")) return false;
        }
        return true;
    }

    internal async Task AfterStartupAsync(string? probe)
    {
        try
        {
            var app = new DirectoryInfo(Path.Combine(storage.Root, "app"));
            var current = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            if (!string.Equals(current.Parent?.FullName, app.FullName, StringComparison.OrdinalIgnoreCase) ||
                app.Attributes.HasFlag(FileAttributes.ReparsePoint) || app.Parent!.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                InstalledVersion(current) != UpdateService.CurrentVersion ||
                !string.Equals(Environment.ProcessPath, Path.Combine(current.FullName, "SurfaceFrame.exe"), StringComparison.OrdinalIgnoreCase))
                return;
            if (probe != null && !Guid.TryParseExact(probe, "N", out _)) return;
            await Task.Delay(TimeSpan.FromSeconds(12));
            if (probe != null && Directory.Exists(Path.Combine(storage.Root, "updates", probe))) return;
            using var guard = File.Open(Path.Combine(storage.Root, "setup.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var older = new List<DirectoryInfo>();
            foreach (var dir in app.EnumerateDirectories())
            {
                if (dir.FullName.Equals(current.FullName, StringComparison.OrdinalIgnoreCase)) continue;
                if (InstalledVersion(dir) is not { } version) continue;
                if (version >= UpdateService.CurrentVersion) return;
                older.Add(dir);
            }
            var settings = storage.Load();
            if (storage.StartupError != null) return;
            string exe = Environment.ProcessPath!;
            UpdateService.SetStartShortcut(exe);
            LocalStorage.ConfigureAutoStart(settings.AutoStart, exe);
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
            foreach (var location in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Startup })
            {
                var path = Environment.GetFolderPath(location);
                if (!Directory.Exists(path)) continue;
                foreach (string link in Directory.EnumerateFiles(path, "*.lnk"))
                {
                    dynamic shortcut = ((dynamic)shell).CreateShortcut(link);
                    string target = shortcut.TargetPath;
                    var old = older.Find(d => string.Equals(target, Path.Combine(d.FullName, "SurfaceFrame.exe"), StringComparison.OrdinalIgnoreCase));
                    if (old == null) continue;
                    shortcut.TargetPath = exe;
                    shortcut.WorkingDirectory = current.FullName;
                    shortcut.IconLocation = exe + ",0";
                    shortcut.Save();
                }
            }
            await Task.Run(() =>
            {
                foreach (var dir in older)
                {
                    try
                    {
                        dir.Refresh();
                        if (InstalledVersion(dir) is not { } version || version >= UpdateService.CurrentVersion ||
                            !SafeTree(dir)) continue;
                        FileSystem.DeleteDirectory(dir.FullName, UIOption.OnlyErrorDialogs,
                            RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                        storage.Log($"Installazione precedente rimossa: {version}");
                    }
                    catch (Exception ex) { storage.Log("Pulizia versione precedente rinviata", ex); }
                }
            });
        }
        catch (Exception ex) { storage.Log("Manutenzione installazione rinviata", ex); }
    }
}
