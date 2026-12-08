namespace DualWave.Core.Engine;

public static class RoleRemapper
{
    /// <summary>v2 effective roles: both running keeps the configuration; a missing output takes over as Everything.</summary>
    public static string[] Remap(IReadOnlyList<string> configured, IReadOnlyList<bool> running)
    {
        if (configured.Count != 2 || running.Count != 2) throw new ArgumentException("DualWave uses exactly two output slots.");
        var roles = configured.ToArray();
        if (running[0] && running[1]) return roles;
        if (running[0]) { roles[0] = OutputRoles.Everything; return roles; }
        if (running[1]) { roles[1] = OutputRoles.Everything; return roles; }
        return roles;
    }
}
