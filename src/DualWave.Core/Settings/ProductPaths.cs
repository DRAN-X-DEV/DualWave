namespace DualWave.Core.Settings;

public static class ProductPaths
{
    public static string DataDirectory => Resolve(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    public static string Resolve(string appData)
    {
        var legacy = Path.Combine(appData, "AuraLink");
        return Directory.Exists(legacy) ? legacy : Path.Combine(appData, "DualWave");
    }
}
