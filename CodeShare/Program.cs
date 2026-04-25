using ModelContextProtocol.Server;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace CodeShare
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var logDirectory = Path.Combine(documentsPath, "CodeShare", "logs");
            Directory.CreateDirectory(logDirectory);
            var logPath = Path.Combine(logDirectory, "codeshare.log");
            
            // Configure Serilog
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File(logPath, 
                    rollingInterval: RollingInterval.Day, // Creates a new file each day for better organization
                    shared: true,
                    retainedFileCountLimit: 7) // Keep 7 days of logs
                .CreateLogger();

            try
            {
                var isMcp = args.Contains("mcp");
                var username = args.FirstOrDefault(a => a != "mcp" && !a.StartsWith("-"));

                Log.Information("================================================================");
                Log.Information("Application starting. Mode: {Mode}, Username: {Username}", 
                    isMcp ? "MCP + Web" : "Web Only", username ?? "Default");

                // Check for folder permissions (Controlled Folder Access)
                CheckFolderPermissions();

                if (isMcp)
                {
                    var webApp = CreateWebApplication(args, username, silenceConsole: true);
                    _ = webApp.RunAsync();

                    await RunMcpServer(args, username, 
                        webApp.Services.GetRequiredService<SettingsService>(),
                        webApp.Services.GetRequiredService<SharingService>());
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

        private static void CheckFolderPermissions()
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
            Directory.CreateDirectory(root);
            var testFile = Path.Combine(root, ".permission_test");

            try
            {
                // Attempt to create and delete a test file to verify write access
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
                    // Open the Ransomware protection page directly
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

            // Use Serilog for all logging
            builder.Host.UseSerilog();

            if (silenceConsole)
            {
                // In MCP mode, we MUST NOT log to console as it corrupts the protocol
                builder.Logging.ClearProviders();
            }

            builder.WebHost.UseUrls("http://0.0.0.0:8000");

            if (!string.IsNullOrEmpty(username))
            {
                builder.Configuration["DeveloperName"] = username;
            }

            builder.Services.AddSingleton<SettingsService>();
            builder.Services.AddSingleton<SharingService>();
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

        private static async Task RunMcpServer(string[] args, string? username, SettingsService settings, SharingService sharing)
        {
            var builder = Host.CreateApplicationBuilder(args);
            
            // McpServer host should also use Serilog but NOT console
            builder.Logging.ClearProviders();
            builder.Services.AddSerilog();

            builder.Services.AddSingleton(settings);
            builder.Services.AddSingleton(sharing);
            builder.Services
                .AddMcpServer()
                .WithStdioServerTransport()
                .WithToolsFromAssembly();

            var host = builder.Build();
            await host.RunAsync();
        }
    }
}

