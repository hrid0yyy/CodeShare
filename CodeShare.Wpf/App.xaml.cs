using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using CodeShare.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;

namespace CodeShare.Wpf;

public partial class App : Application
{
    private readonly IHost _host;

    public App()
    {
        _host = Host.CreateDefaultBuilder()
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

    protected override async void OnStartup(StartupEventArgs e)
    {
        await _host.StartAsync();

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.Show();

        base.OnStartup(e);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        using (_host)
        {
            await _host.StopAsync();
        }

        base.OnExit(e);
    }
}
