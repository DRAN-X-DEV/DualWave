using Microsoft.Win32;
using System.Windows;

namespace DualWave.App.Themes;

public static class ThemeManager
{
    public static bool IsDark { get; private set; } = true;
    public static string Current { get; private set; } = "Dark";
    public static event Action? ThemeChanged;

    public static void Apply(string appearance)
    {
        var theme = Resolve(appearance);
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"Themes/{theme}.xaml", UriKind.Relative)
        };
        var merged = Application.Current.Resources.MergedDictionaries;
        // Tokens (0), theme (1), Apple templates (2).
        if (merged.Count > 1) merged[1] = dictionary;
        else merged.Insert(0, dictionary);
        IsDark = theme == "Dark";
        Current = theme;
        ThemeChanged?.Invoke();
    }

    public static string Resolve(string appearance)
    {
        if (appearance.Equals("Dark", StringComparison.OrdinalIgnoreCase)) return "Dark";
        if (appearance.Equals("Light", StringComparison.OrdinalIgnoreCase)) return "Light";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int light && light != 0 ? "Light" : "Dark";
        }
        catch { return "Dark"; }
    }
}
