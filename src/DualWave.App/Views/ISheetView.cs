namespace DualWave.App.Views;

/// <summary>Sheet content that asks the host window to close the bottom sheet.</summary>
public interface ISheetView
{
    event Action? CloseRequested;
}
