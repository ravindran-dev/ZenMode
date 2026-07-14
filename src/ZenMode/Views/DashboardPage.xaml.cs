using ZenMode.Services.Interfaces;
using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ZenMode.Views;

public sealed partial class DashboardPage : Page
{
    public DashboardViewModel ViewModel { get; }

    public DashboardPage()
    {
        ViewModel = App.Services.GetRequiredService<DashboardViewModel>();
        InitializeComponent();
        ViewModel.UnsavedWorkDetected += OnUnsavedWorkDetected;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    public string FormatPercent(double value) => $"{value:0}%";

    private async void OnUnsavedWorkDetected(object? sender, List<CloseResult> skipped)
    {
        var names = skipped.Select(s => s.ProcessName).ToList();
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Unsaved work detected",
            Content = $"These apps look like they have unsaved work:\n\n• {string.Join("\n• ", names)}\n\n" +
                      "Close them anyway? Unsaved changes will be lost.",
            PrimaryButtonText = "Close anyway",
            CloseButtonText = "Leave them open",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.ForceCloseSkippedAsync(names);
    }
}
