using System.Windows;
using DualWave.App.Themes;

namespace DualWave.App.Views;

/// <summary>Asks for a custom speaker name. An empty result restores the Windows name.</summary>
public partial class RenameDeviceWindow : Window
{
    public RenameDeviceWindow(string currentName, string windowsName)
    {
        InitializeComponent();
        TitleText.Text = $"Rename “{currentName}”";
        HintText.Text = windowsName.Length > 0
            ? $"Windows calls it “{windowsName}”. The name is saved on this PC and follows the speaker when it reconnects."
            : "The name is saved on this PC and follows the speaker when it reconnects.";
        NameBox.Text = currentName;
        NameBox.SelectAll();
        Loaded += (_, _) => NameBox.Focus();
    }

    /// <summary>The chosen name, or null when the user cancelled.</summary>
    public string? Result { get; private set; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Result = NameBox.Text.Trim();
        DialogResult = true;
        Close();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        Result = "";
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Result = null;
        DialogResult = false;
        Close();
    }
}
