using DualWave.Core.Abstractions;

namespace DualWave.Windows.Capture;

/// <summary>Decides which capture mode to use. All probes are injectable so the decision
/// paths can be tested with fake endpoints.</summary>
public sealed class CaptureModeSelector
{
    private readonly Func<bool> _cableExists;
    private readonly Func<bool> _bluetoothExists;
    private readonly Func<bool> _userAcceptsDriverInstall;
    private readonly Func<bool> _attemptDriverInstall;

    public CaptureModeSelector(
        Func<bool>? cableExists = null,
        Func<bool>? bluetoothExists = null,
        Func<bool>? userAcceptsDriverInstall = null,
        Func<bool>? attemptDriverInstall = null)
    {
        _cableExists = cableExists ?? (() => false);
        _bluetoothExists = bluetoothExists ?? (() => false);
        _userAcceptsDriverInstall = userAcceptsDriverInstall ?? (() => false);
        _attemptDriverInstall = attemptDriverInstall ?? (() => false);
    }

    /// <summary>Decision logic per V3 spec section 2.</summary>
    public CaptureModeDecision Decide()
    {
        // 1. If the virtual cable endpoint already exists -> Full mode.
        if (_cableExists()) return CaptureModeDecision.Full;

        // 2. Else offer to install it (needs admin). If the user accepts and it succeeds -> Full.
        if (_userAcceptsDriverInstall() && _attemptDriverInstall()) return CaptureModeDecision.Full;

        // 3. Else -> Lite mode if a Bluetooth speaker is present.
        if (_bluetoothExists()) return CaptureModeDecision.Lite;

        // 4. Else -> Not available.
        return CaptureModeDecision.NotAvailable;
    }
}

public enum CaptureModeDecision { Full, Lite, NotAvailable }
