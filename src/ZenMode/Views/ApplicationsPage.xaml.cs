using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ZenMode.Views;

public sealed partial class ApplicationsPage : Page
{
    public ApplicationsViewModel ViewModel { get; }

    public ApplicationsPage()
    {
        ViewModel = App.Services.GetRequiredService<ApplicationsViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.RefreshAsync();
    }
}
