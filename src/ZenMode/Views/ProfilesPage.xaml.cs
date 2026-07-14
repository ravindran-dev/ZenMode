using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ZenMode.Views;

public sealed partial class ProfilesPage : Page
{
    public ProfilesViewModel ViewModel { get; }

    public ProfilesPage()
    {
        ViewModel = App.Services.GetRequiredService<ProfilesViewModel>();
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }

    private void AddWebsite_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.AddWebsite(NewWebsiteBox.Text);
        NewWebsiteBox.Text = string.Empty;
    }

    private void NewWebsiteBox_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            ViewModel.AddWebsite(NewWebsiteBox.Text);
            NewWebsiteBox.Text = string.Empty;
            e.Handled = true;
        }
    }
}
