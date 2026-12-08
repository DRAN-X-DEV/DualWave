using System.Reflection;

namespace DualWave.App.Services;

public static class ProductInfo
{
    public static string Version
    {
        get
        {
            var assembly = typeof(ProductInfo).Assembly;
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                .Split('+', 2)[0]
                ?? assembly.GetName().Version?.ToString()
                ?? "0.9.0-beta";
        }
    }
}
