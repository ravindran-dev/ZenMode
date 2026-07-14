using System.Reflection;
using Microsoft.UI.Xaml.Controls;

namespace ZenMode.Views;

public sealed partial class AboutPage : Page
{
    public string VersionText { get; }

    public AboutPage()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText = $"Version {version?.ToString(3) ?? "1.0.0"} — Windows App SDK / WinUI 3";
        InitializeComponent();
    }
}
