using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ZenMode.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = App.Services.GetRequiredService<SettingsViewModel>();
        InitializeComponent();

        // File pickers need the window handle in WinUI 3 desktop apps.
        ViewModel.PickImportFileAsync = async () =>
        {
            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.Window!));
            picker.FileTypeFilter.Add(".json");
            var file = await picker.PickSingleFileAsync();
            return file?.Path;
        };

        ViewModel.PickExportFileAsync = async suggestedName =>
        {
            var picker = new FileSavePicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.Window!));
            string ext = System.IO.Path.GetExtension(suggestedName);
            picker.FileTypeChoices.Add(ext == ".db" ? "SQLite database" : "JSON", [ext]);
            picker.SuggestedFileName = System.IO.Path.GetFileNameWithoutExtension(suggestedName);
            var file = await picker.PickSaveFileAsync();
            return file?.Path;
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadAsync();
    }
}
