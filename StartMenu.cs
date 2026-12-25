using System.IO;

namespace Shelf;

public static class StartMenu
{
    static readonly string Programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);

    // Adds Shelf and moves the Roblox Player shortcut aside. The install and roblox:// links stay as they are.
    public static void TakeOver()
    {
        var shelf = Path.Combine(Programs, "Shelf.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var link = shell.CreateShortcut(shelf);
        link.TargetPath = Environment.ProcessPath;
        link.Save();

        var roblox = Path.Combine(Programs, "Roblox", "Roblox Player.lnk");
        if (!File.Exists(roblox)) return;
        var backup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shelf");
        Directory.CreateDirectory(backup);
        File.Move(roblox, Path.Combine(backup, "Roblox Player.lnk"), true);
    }
}
