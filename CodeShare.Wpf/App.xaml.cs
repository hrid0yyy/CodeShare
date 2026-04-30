using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using CodeShare.Server;
using CodeShare.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Serilog;
using System.IO;

namespace CodeShare.Wpf;

public partial class App : Application
{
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
                    
                    services.AddSingleton<MainWindow>();
                    services.AddSingleton<ViewModels.TeammatesViewModel>();
                    services.AddSingleton<ViewModels.SharesViewModel>();
                    services.AddTransient<Views.TeammatesView>();
                    services.AddTransient<Views.SharesView>();
                    services.AddTransient<Views.SettingsView>();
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
            Log.CloseAndFlush();
            base.OnExit(e);
        }
    }
}
