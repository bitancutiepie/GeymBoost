using System.Windows;
using System.Windows.Interop;
using GameBoost.Core.Interop;
using GameBoost.Core.Models;

namespace GameBoost.UI;

public partial class WhitelistDialog : Window
{
    private readonly AppConfig _source;
    public AppConfig? UpdatedConfig { get; private set; }

    public WhitelistDialog(AppConfig current)
    {
        InitializeComponent();
        _source = current;

        ProtectedBox.Text = string.Join(Environment.NewLine, current.ProtectedProcesses);
        HeavyBox.Text = string.Join(Environment.NewLine, current.HeavyAppsToClose);
        UtilityBox.Text = string.Join(Environment.NewLine, current.UtilityAppsToPauseAndRelaunch);

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            DwmNative.EnableDarkTitleBar(hwnd);
        };
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        _source.ProtectedProcesses = ParseLines(ProtectedBox.Text);
        _source.HeavyAppsToClose = ParseLines(HeavyBox.Text);
        _source.UtilityAppsToPauseAndRelaunch = ParseLines(UtilityBox.Text);

        UpdatedConfig = _source;
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static List<string> ParseLines(string raw)
    {
        return raw
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? line[..^4] : line)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
