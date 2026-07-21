using ZenMode.Services;
using ZenMode.Services.Interfaces;
using ZenMode.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ZenMode;

public partial class App : Application
{
    /// <summary>Application-wide service provider (composition root).</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    public static MainWindow? Window { get; private set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        Services = ConfigureServices();

        var log = Services.GetRequiredService<ILogService>();
        log.Info("ZenMode starting.");

        // AppDomain-level guard for exceptions on background threads.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            log.Error("Unhandled AppDomain exception.", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            log.Error("Unobserved task exception.", e.Exception);
            e.SetObserved();
        };

        await Services.GetRequiredService<IDatabaseService>().InitializeAsync();
        Services.GetRequiredService<INotificationService>().Initialize();

        // If a previous session crashed mid-focus, put the system back first.
        var session = Services.GetRequiredService<IFocusSessionService>();
        bool recovered = await session.RecoverOrphanedSessionAsync();

        // Background intelligence.
        Services.GetRequiredService<ISystemMonitorService>().Start();
        var settings = await Services.GetRequiredService<ISettingsService>().GetAsync();
        if (settings.SmartAppDetection || settings.AutoFocusPrompts)
            Services.GetRequiredService<IAppDetectionService>().Start();

        // These subscribe to session state in their constructors.
        Services.GetRequiredService<BreakReminderService>().Enabled = settings.BreakRemindersEnabled;
        _ = Services.GetRequiredService<InterruptionTrackerService>();

        WireSmartToasts(settings);

        Window = new MainWindow();
        bool startMinimized = Environment.GetCommandLineArgs().Contains("--minimized");
        if (startMinimized && settings.MinimizeToTray)
            Window.MinimizeToTrayOnFirstShow = true;
        Window.Activate();

        if (recovered)
        {
            Services.GetRequiredService<INotificationService>().ShowToast(
                "System restored",
                "A previous focus session did not end cleanly. ZenMode has restored your notifications, websites and power plan.");
        }
    }

    private void WireSmartToasts(Models.AppSettings settings)
    {
        var notifications = Services.GetRequiredService<INotificationService>();
        var detection = Services.GetRequiredService<IAppDetectionService>();
        var session = Services.GetRequiredService<IFocusSessionService>();

        if (settings.AutoFocusPrompts)
        {
            detection.DevelopmentAppDetected += (_, ide) =>
            {
                if (session.State == FocusSessionState.Idle)
                    notifications.ShowToast(
                        $"{ide} detected",
                        "Start a Coding Focus session?",
                        ("start-coding-focus", "Start Coding Focus"), ("dismiss", "Not now"));
            };
        }

        if (settings.SmartAppDetection)
        {
            detection.DistractionsDetected += (_, apps) =>
            {
                if (session.State != FocusSessionState.Active) return;
                string names = string.Join(", ", apps.Select(a => a.Name).Take(3));
                notifications.ShowToast(
                    "Distractions detected",
                    $"{names} started during your focus session. Close them?",
                    ("close-distractions", "Close them"), ("dismiss", "Ignore"));
            };
        }

        notifications.ToastActionInvoked += async (_, action) =>
        {
            try
            {
                var dispatcher = Window?.DispatcherQueue;
                switch (action)
                {
                    case "start-coding-focus" when session.State == FocusSessionState.Idle:
                    {
                        var profiles = await Services.GetRequiredService<IProfileService>().GetAllAsync();
                        var coding = profiles.FirstOrDefault(p =>
                            p.Name.Contains("Coding", StringComparison.OrdinalIgnoreCase)) ?? profiles.FirstOrDefault();
                        if (coding is not null)
                        {
                            if (dispatcher is not null)
                                dispatcher.TryEnqueue(async () => await session.StartAsync(coding));
                            else
                                await session.StartAsync(coding);
                        }
                        break;
                    }
                    case "close-distractions" when session.State == FocusSessionState.Active:
                    {
                        var profile = session.ActiveProfile;
                        if (profile is not null)
                            await session.ForceCloseAsync(profile.AppsToClose);
                        break;
                    }
                    case "end-session" when session.State == FocusSessionState.Active:
                        if (dispatcher is not null)
                            dispatcher.TryEnqueue(async () => await session.EndAsync());
                        else
                            await session.EndAsync();
                        break;
                }
            }
            catch (Exception ex)
            {
                Services.GetRequiredService<ILogService>().Error("Toast action failed.", ex);
            }
        };
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // Infrastructure
        services.AddSingleton<ILogService, LogService>();
        services.AddSingleton<IDatabaseService, DatabaseService>();
        services.AddSingleton<ISettingsService, SettingsService>();

        // Domain services
        services.AddSingleton<IProfileService, ProfileService>();
        services.AddSingleton<IProcessService, ProcessService>();
        services.AddSingleton<IHostsFileService, HostsFileService>();
        services.AddSingleton<IPowerPlanService, PowerPlanService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IWorkspaceService, WorkspaceService>();
        services.AddSingleton<IAnalyticsService, AnalyticsService>();
        services.AddSingleton<ISystemMonitorService, SystemMonitorService>();
        services.AddSingleton<IAppDetectionService, AppDetectionService>();
        services.AddSingleton<ISuggestionService, SuggestionService>();
        services.AddSingleton<IStartupService, StartupService>();
        services.AddSingleton<IFocusSessionService, FocusSessionService>();
        services.AddSingleton<BreakReminderService>();
        services.AddSingleton<InterruptionTrackerService>();
        services.AddSingleton<TrayIconService>();
        services.AddSingleton<IGlobalHotkeyService, GlobalHotkeyService>();

        // ViewModels — dashboard is singleton so session state survives navigation.
        services.AddSingleton(_ => DispatcherQueue.GetForCurrentThread());
        services.AddSingleton<DashboardViewModel>();
        services.AddTransient<ProfilesViewModel>();
        services.AddTransient<ApplicationsViewModel>();
        services.AddTransient<WebsiteBlockingViewModel>();
        services.AddTransient<AnalyticsViewModel>();
        services.AddTransient<SettingsViewModel>();

        return services.BuildServiceProvider();
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            Services?.GetService<ILogService>()?.Error("Unhandled UI exception.", e.Exception);

            // Best effort: never leave the machine modified because we crashed.
            var session = Services?.GetService<IFocusSessionService>();
            if (session?.State is FocusSessionState.Active or FocusSessionState.Starting)
            {
                e.Handled = true; // keep the process alive long enough to restore
                _ = session.EndAsync();
            }
        }
        catch
        {
            // The startup recovery path handles whatever we could not undo here.
        }
    }
}
