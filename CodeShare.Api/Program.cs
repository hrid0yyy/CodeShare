using ModelContextProtocol.Server;
using Serilog;
using CodeShare.Interfaces;
using CodeShare.Services;
using CodeShare.Infrastructure;
using CodeShare.Mcp;

namespace CodeShare
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            ConfigureLogging();

            try
            {
                var isMcp = args.Contains("mcp");
                var username = args.FirstOrDefault(a => a != "mcp" && !a.StartsWith("-"));

                Log.Information("================================================================");
                Log.Information("Application starting. Mode: {Mode}, Username: {Username}", 
                    isMcp ? "MCP + Web" : "Web Only", username ?? "Default");

                // Check for folder permissions
                var fileService = new FileService();
                CheckFolderPermissions(fileService.GetDefaultRoot());

                if (isMcp)
                {
                    var webApp = CreateWebApplication(args, username, silenceConsole: true);
                    _ = webApp.RunAsync();

                    await RunMcpServer(args, webApp.Services);
                    return;
                }

                var app = CreateWebApplication(args, username, silenceConsole: false);
                await app.RunAsync();
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Application terminated unexpectedly");
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static void ConfigureLogging()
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
        }

        private static void CheckFolderPermissions(string root)
        {
            Directory.CreateDirectory(root);
            var testFile = Path.Combine(root, ".permission_test");

            try
            {
                File.WriteAllText(testFile, "test");
                File.Delete(testFile);
                Log.Information("Folder write permissions verified.");
            }
            catch (UnauthorizedAccessException)
            {
                Log.Warning("!!! SECURITY ALERT: Write access to Documents/CodeShare is BLOCKED !!!");
                Log.Warning("This is likely caused by Windows 'Controlled Folder Access'.");
                Log.Warning("Opening Windows Security settings for you... Please allow CodeShare.exe.");

                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "windowsdefender://ransomwareprotection",
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to open Windows Security settings automatically.");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "An unexpected error occurred while checking folder permissions.");
            }
        }

        private static WebApplication CreateWebApplication(string[] args, string? username, bool silenceConsole)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.UseSerilog();

            if (silenceConsole)
            {
                builder.Logging.ClearProviders();
            }

            builder.WebHost.UseUrls("http://0.0.0.0:8000");

            if (!string.IsNullOrEmpty(username))
            {
                builder.Configuration["DeveloperName"] = username;
            }

            // Register Services
            builder.Services.AddSingleton<ISettingsService, SettingsService>();
            builder.Services.AddSingleton<ISharingService, SharingService>();
            builder.Services.AddSingleton<IFileService, FileService>();
            builder.Services.AddSingleton<IPeerService, PeerService>();
            
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            builder.Services.AddHostedService<DiscoveryService>();

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseAuthorization();
            app.MapControllers();

            return app;
        }

        private static async Task RunMcpServer(string[] args, IServiceProvider serviceProvider)
        {
            var builder = Host.CreateApplicationBuilder(args);
            builder.Logging.ClearProviders();
            builder.Services.AddSerilog();

            // Share the same service instances
            builder.Services.AddSingleton(serviceProvider.GetRequiredService<ISettingsService>());
            builder.Services.AddSingleton(serviceProvider.GetRequiredService<ISharingService>());
            builder.Services.AddSingleton(serviceProvider.GetRequiredService<IFileService>());
            builder.Services.AddSingleton(serviceProvider.GetRequiredService<IPeerService>());

            builder.Services
                .AddMcpServer()
                .WithStdioServerTransport()
                .WithToolsFromAssembly(typeof(McpTools).Assembly);

            var host = builder.Build();
            await host.RunAsync();
        }
    }
}
