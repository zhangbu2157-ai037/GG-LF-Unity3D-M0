using System;
using System.IO;

// Shared by the standalone launcher and Unity. Never changes the desktop display.
public static class DisplayBrightness
{
    public const int Default = 50;
    static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeneGear", "LawnFragments3D"); } }
    static string FileName { get { return Path.Combine(Folder, "brightness.txt"); } }

    public static int Read()
    {
        try
        {
            int n;
            return File.Exists(FileName) && int.TryParse(File.ReadAllText(FileName), out n) && n >= 0 && n <= 100 ? n : Default;
        }
        catch (IOException) { return Default; }
        catch (UnauthorizedAccessException) { return Default; }
    }

    public static bool Save(int value)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FileName, Math.Max(0, Math.Min(100, value)).ToString());
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
