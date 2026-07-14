using ZenMode.Services;
using ZenMode.Services.Interfaces;
using ZenMode.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace ZenMode;

public sealed partial class MainWindow : Window
{
    private readonly TrayIconService _tray;
    private readonly IFocusSessionService _session;
    private readonly ISettingsService _settings;
    private Models.AppSettings _currentSettings = new();
    private bool _reallyClose;

    public bool MinimizeToTrayOnFirstShow { get; set; }

    public MainWindow()
    {
        InitializeComponent();

        Title = "ZenMode";

        // Fluent: Mica backdrop with acrylic fallback handled by the system.
        SystemBackdrop = new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        _tray = App.Services.GetRequiredService<TrayIconService>();
        _session = App.Services.GetRequiredService<IFocusSessionService>();
        _settings = App.Services.GetRequiredService<ISettingsService>();

        IntPtr hwnd = WindowNative.GetWindowHandle(this);
        _tray.Attach(hwnd);

        _session.StateChanged += (_, state) => DispatcherQueue.TryEnqueue(() =>
        {
            SessionBadge.Visibility = state == FocusSessionState.Active
                ? Visibility.Visible : Visibility.Collapsed;
            SessionBadgeText.Text = $"Focus Mode — {_session.ActiveProfile?.Name}";
            if (state == FocusSessionState.Active)
                _tray.UpdateTooltip($"ZenMode — {_session.ActiveProfile?.Name} session active");
        });

        // Keep a synchronous snapshot of settings: Window.Closed must decide
        // whether to cancel the close before any await.
        _ = WarmSettingsAsync();
        _settings.SettingsChanged += (_, s) => _currentSettings = s;

        Closed += OnClosed;
        Activated += OnFirstActivated;

        ContentFrame.Navigate(typeof(DashboardPage));
        _ = ApplyThemeAsync();
    }

    private void OnFirstActivated(object sender, WindowActivatedEventArgs args)
    {
        Activated -= OnFirstActivated;
        if (MinimizeToTrayOnFirstShow)
            _tray.MinimizeToTray();
    }

    private async Task WarmSettingsAsync() => _currentSettings = await _settings.GetAsync();

    private async void OnClosed(object sender, WindowEventArgs args)
    {
        if (_reallyClose) return;

        // Close-to-tray keeps sessions monitored while the window is hidden.
        if (_currentSettings.CloseToTray && _session.State == FocusSessionState.Active)
        {
            args.Handled = true;
            _tray.MinimizeToTray();
            return;
        }

        // A session is active and we are really quitting: restore everything first.
        if (_session.State == FocusSessionState.Active)
        {
            args.Handled = true;
            await _session.EndAsync();
            _reallyClose = true;
            _tray.Dispose();
            Close();
            return;
        }

        _tray.Dispose();
        App.Services.GetRequiredService<ISystemMonitorService>().Stop();
    }

    public void NavigateTo(string tag)
    {
        var item = FindItem(tag);
        if (item is not null)
            NavView.SelectedItem = item;
    }

    private NavigationViewItem? FindItem(string tag) =>
        NavView.MenuItems.Concat(NavView.FooterMenuItems)
            .OfType<NavigationViewItem>()
            .FirstOrDefault(i => (string?)i.Tag == tag);

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        Type? page = (string?)item.Tag switch
        {
            "dashboard" => typeof(DashboardPage),
            "profiles" => typeof(ProfilesPage),
            "applications" => typeof(ApplicationsPage),
            "blocking" => typeof(WebsiteBlockingPage),
            "analytics" => typeof(AnalyticsPage),
            "settings" => typeof(SettingsPage),
            "about" => typeof(AboutPage),
            _ => null
        };
        if (page is not null && ContentFrame.CurrentSourcePageType != page)
            ContentFrame.Navigate(page);
    }

    private async Task ApplyThemeAsync()
    {
        var settings = await _settings.GetAsync();
        if (Content is FrameworkElement root)
        {
            root.RequestedTheme = settings.Theme switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
        }

        _settings.SettingsChanged += (_, s) => DispatcherQueue.TryEnqueue(() =>
        {
            if (Content is FrameworkElement fe)
            {
                fe.RequestedTheme = s.Theme switch
                {
                    "Light" => ElementTheme.Light,
                    "Dark" => ElementTheme.Dark,
                    _ => ElementTheme.Default
                };
            }
        });
    }
}
