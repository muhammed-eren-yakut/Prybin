using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Prybin.App.Services;
using Prybin.App.ViewModels;
using Prybin.Core.Services;

namespace Prybin.App;

public partial class App : Application
{
    private SingleInstanceService? _singleInstance;
    private TrayService? _trayService;
    private MainViewModel? _mainViewModel;
    private readonly object _ipcLock = new();
    private readonly List<string> _pendingIpcArgs = [];
    private CancellationTokenSource? _ipcDebounceCts;

    public static bool IsExplicitExit { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            _mainViewModel?.ReportExternalError(args.Exception.Message);
        };

        try
        {
            _singleInstance = new SingleInstanceService();
        if (!_singleInstance.TryAcquirePrimary())
        {
            SingleInstanceService.SendArgsToPrimary(e.Args);
            Shutdown();
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _mainViewModel = new MainViewModel();
        ApplyTheme(_mainViewModel.SelectedTheme);

        // Keep registry paths in sync if the portable Prybin.exe was moved
        if (ContextMenuService.IsRegistered())
        {
            ContextMenuService.SetRegistered(true, _mainViewModel.ContextMenuDirectExtract, LocalizationService.Get("ContextMenuLabel"));
        }

        if (StartupService.IsEnabled())
        {
            StartupService.SetEnabled(true);
        }

        var window = new MainWindow(_mainViewModel);
        MainWindow = window;

        _trayService = new TrayService(
            onOpenRequested: () => Dispatcher.Invoke(ShowAndActivateMainWindow),
            onExitRequested: () => Dispatcher.Invoke(RequestExit));
        _trayService.UpdateLabels(LocalizationService.Get("TrayOpen"), LocalizationService.Get("TrayExit"));
        _trayService.UpdateTheme(ResolveIsDarkTheme(_mainViewModel.SelectedTheme));
        _trayService.SetVisible(_mainViewModel.MinimizeToTray || e.Args.Any(IsMinimizedFlag));

        _mainViewModel.TraySettingsChanged += () =>
        {
            _trayService?.UpdateLabels(LocalizationService.Get("TrayOpen"), LocalizationService.Get("TrayExit"));
            _trayService?.SetVisible(_mainViewModel.MinimizeToTray || (MainWindow is { IsVisible: false }));
        };

        _singleInstance.StartListening(EnqueueIpcArgs);

        var startMinimized = e.Args.Any(IsMinimizedFlag);
        var extractNow = e.Args.Any(IsExtractNowFlag);
        var hasFiles = e.Args.Any(a => !IsFlag(a) && File.Exists(a));

        if (!startMinimized && !(extractNow && hasFiles))
        {
            window.Show();
        }

        if (hasFiles)
        {
            await HandleIncomingArgsAsync(e.Args, showWhenNoFiles: false);
            if (extractNow && !_mainViewModel.MinimizeToTray && !window.IsVisible)
            {
                RequestExit();
            }
        }
        }
        catch (Exception ex)
        {
            _mainViewModel?.ReportExternalError(ex.Message);
        }
    }

    public static void ApplyTheme(string themeSetting)
    {
        if (Current is null)
        {
            return;
        }

        Current.ThemeMode = themeSetting switch
        {
            "dark" => ThemeMode.Dark,
            "light" => ThemeMode.Light,
            _ => ThemeMode.System
        };

        var isDark = ResolveIsDarkTheme(themeSetting);

        Current.Resources["ModalSurfaceBrush"] = new SolidColorBrush(
            isDark ? System.Windows.Media.Color.FromRgb(0x20, 0x20, 0x24) : System.Windows.Media.Color.FromRgb(0xFA, 0xFA, 0xFC));
        Current.Resources["ModalBorderBrush"] = new SolidColorBrush(
            isDark ? System.Windows.Media.Color.FromRgb(0x3F, 0x3F, 0x46) : System.Windows.Media.Color.FromRgb(0xD4, 0xD4, 0xD8));

        (Current as App)?._trayService?.UpdateTheme(isDark);
    }

    private static bool ResolveIsDarkTheme(string themeSetting) => themeSetting switch
    {
        "dark" => true,
        "light" => false,
        _ => IsSystemDarkTheme()
    };

    public void RequestExit()
    {
        IsExplicitExit = true;
        DisposeIpcDebounce();
        _trayService?.Dispose();
        _singleInstance?.Dispose();
        _mainViewModel?.Dispose();
        ExtractionCoordinator.ShutdownPdfium();
        Shutdown();
    }

    private void DisposeIpcDebounce()
    {
        lock (_ipcLock)
        {
            _ipcDebounceCts?.Cancel();
            _ipcDebounceCts?.Dispose();
            _ipcDebounceCts = null;
            _pendingIpcArgs.Clear();
        }
    }

    private void ShowAndActivateMainWindow()
    {
        if (MainWindow is null)
        {
            return;
        }

        if (!MainWindow.IsVisible)
        {
            MainWindow.Show();
        }

        if (MainWindow.WindowState == WindowState.Minimized)
        {
            MainWindow.WindowState = WindowState.Normal;
        }

        MainWindow.Activate();
        MainWindow.Focus();
    }

    private void EnqueueIpcArgs(string[] args)
    {
        CancellationToken token;
        lock (_ipcLock)
        {
            _pendingIpcArgs.AddRange(args);
            _ipcDebounceCts?.Cancel();
            _ipcDebounceCts?.Dispose();
            _ipcDebounceCts = new CancellationTokenSource();
            token = _ipcDebounceCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(300, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            string[] merged;
            lock (_ipcLock)
            {
                if (token.IsCancellationRequested || _pendingIpcArgs.Count == 0)
                {
                    return;
                }

                merged = [.. _pendingIpcArgs];
                _pendingIpcArgs.Clear();
            }

            await Dispatcher.InvokeAsync(async () =>
            {
                if (IsExplicitExit)
                {
                    return;
                }

                try
                {
                    await HandleIncomingArgsAsync(merged, showWhenNoFiles: true);
                }
                catch (Exception ex)
                {
                    _mainViewModel?.ReportExternalError(ex.Message);
                }
            });
        }, CancellationToken.None);
    }

    private async Task HandleIncomingArgsAsync(string[] args, bool showWhenNoFiles)
    {
        var extractNow = args.Any(IsExtractNowFlag);
        var files = args.Where(a => !IsFlag(a) && File.Exists(a)).ToList();

        if (files.Count > 0 && _mainViewModel is not null)
        {
            if (!extractNow)
            {
                ShowAndActivateMainWindow();
            }

            await _mainViewModel.ScanFilesAsync(files, extractImmediately: extractNow);
        }
        else if (showWhenNoFiles)
        {
            ShowAndActivateMainWindow();
        }
    }

    private static bool IsMinimizedFlag(string arg)
        => string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase);

    private static bool IsExtractNowFlag(string arg)
        => string.Equals(arg, "--extract-now", StringComparison.OrdinalIgnoreCase);

    private static bool IsFlag(string arg)
        => IsMinimizedFlag(arg) || IsExtractNowFlag(arg);

    private static bool IsSystemDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val)
            {
                return val == 0;
            }
        }
        catch
        {
            // Default to dark if unreadable
        }

        return true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!IsExplicitExit)
        {
            DisposeIpcDebounce();
            _trayService?.Dispose();
            _singleInstance?.Dispose();
            _mainViewModel?.Dispose();
            ExtractionCoordinator.ShutdownPdfium();
        }

        base.OnExit(e);
    }
}
