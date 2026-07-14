using System.Collections.Specialized;
using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ZenMode.Views;

public sealed partial class WebsiteBlockingPage : Page
{
    public WebsiteBlockingViewModel ViewModel { get; }

    public bool HasNoActiveBlocks => ViewModel.ActiveBlocks.Count == 0;

    public WebsiteBlockingPage()
    {
        ViewModel = App.Services.GetRequiredService<WebsiteBlockingViewModel>();
        InitializeComponent();
        ViewModel.ActiveBlocks.CollectionChanged += OnActiveBlocksChanged;
    }

    private void OnActiveBlocksChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        Bindings.Update();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }
}
