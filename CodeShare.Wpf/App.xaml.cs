using System.Threading;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using CodeShare.Server;
using CodeShare.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Serilog;
using System.IO;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using CodeShare.Desktop.Services;

namespace CodeShare.Desktop;

public partial class App : Application
{
    private const string MutexName = "CodeShare_SingleInstance_8000";
    private const string EventName = "CodeShare_ShowWindow_8000";

    private static Mutex? _mutex;
    private EventWaitHandle? _showWindowEvent;
    private readonly IHost _host;

    public App()
    {
        ConfigureLogging();

        _host = Host.CreateDefaultBuilder()
            .UseSerilog()
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseUrls("http://0.0.0.0:8000");
                webBuilder.ConfigureServices((context, services) =>
                {
                    services.AddCodeShareCore(context.Configuration);
                    services.AddCodeShareDiscovery();
                    services.AddCodeShareControllers();

                    services.AddSingleton<INavigationViewPageProvider, PageService>();
                    services.AddSingleton<INavigationService, NavigationService>();
                    services.AddSingleton<ISnackbarService, SnackbarService>();
                    services.AddSingleton<IContentDialogService, ContentDialogService>();

                    services.AddSingleton<MainWindow>();

                    services.AddSingleton<ViewModels.TeammatesViewModel>();
                    services.AddSingleton<ViewModels.SharesViewModel>();
                    services.AddSingleton<ViewModels.SettingsViewModel>();

                    services.AddTransient<Views.TeammatesPage>();
                    services.AddTransient<Views.SharesPage>();
                    services.AddTransient<Views.SettingsPage>();
                });
                webBuilder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseMiddleware<BearerTokenMiddleware>();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapControllers();
                    });
                });
            })
            .Build();
    }

    private void ConfigureLogging()
    {
        var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var logDirectory = Path.Combine(documentsPath, "CodeShare", "logs");
        Directory.CreateDirectory(logDirectory);
        var logPath = Path.Combine(logDirectory, "codeshare.log");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(logPath,
                rollingInterval: RollingInterval.Day,
                shared: true,
                retainedFileCountLimit: 7)
            .CreateLogger();

        Log.Information("WPF Application starting...");
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out bool isNew);

        if (!isNew)
        {
            // Server already running — signal the existing instance to show its window
            try
            {
                var evt = EventWaitHandle.OpenExisting(EventName);
                evt.Set();
                evt.Dispose();
            }
            catch { }

            Shutdown();
            return;
        }

        // First instance — create the signal event and listen for it
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        var listener = new Thread(() =>
        {
            while (_showWindowEvent != null)
            {
                try
                {
                    if (!_showWindowEvent.WaitOne(500)) continue;
                    Dispatcher.Invoke(() =>
                    {
                        if (MainWindow != null)
                        {
                            MainWindow.Show();
                            MainWindow.WindowState = WindowState.Normal;
                            MainWindow.Activate();
                        }
                    });
                }
                catch { break; }
            }
        }) { IsBackground = true };
        listener.Start();

        try
        {
            await _host.StartAsync();

            var sharingService = _host.Services.GetRequiredService<ISharingService>();
            await sharingService.InitializeAsync();

            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            mainWindow.Show();

            base.OnStartup(e);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Host failed to start");
            MessageBox.Show($"Failed to start: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        Log.Information("WPF Application exiting...");
        try
        {
            _showWindowEvent?.Set();
            _showWindowEvent?.Dispose();
            _showWindowEvent = null;

            using (_host)
            {
                await _host.StopAsync(TimeSpan.FromSeconds(5));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during application shutdown");
        }
        finally
        {
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }
}
