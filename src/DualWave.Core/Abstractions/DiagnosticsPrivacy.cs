namespace DualWave.Core.Abstractions;

/// <summary>Produces endpoint summaries suitable for user-shared diagnostics.</summary>
public static class DiagnosticsPrivacy
{
    public static string DescribeRenderEndpoint(int index, AudioEndpoint endpoint) =>
        $"Output {index + 1}: {endpoint.Kind} | {endpoint.Format.SampleRate} Hz, {endpoint.Format.Channels} ch | active={endpoint.IsActive}";
}
