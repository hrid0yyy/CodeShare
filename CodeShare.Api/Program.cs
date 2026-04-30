using ModelContextProtocol.Server;
using Serilog;
using CodeShare.Interfaces;
using CodeShare.Services;
using CodeShare.Infrastructure;
using CodeShare.Mcp;
using CodeShare.Server;

namespace CodeShare
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            ConfigureLogging();

            try
            {
                var options = ParseOptions(args);

                Log.Information("================================================================");
                Log.Information("Application starting. Mode: {Mode}, Username: {Username}, URL: {Url}", 
                    options.Mode, options.DeveloperName ?? "Default", options.FullBindUrl);

                // Check for folder permissions
                var fileService = new FileService();
                CheckFolderPermissions(fileService.GetDefaultRoot());

                if (options.Mode.Equals("mcp", StringComparison.OrdinalIgnoreCase))
                {
                    await RunMcpServer(args, options);
                    return;
                }

                bool includeMcp = options.Mode.Equals("both", StringComparison.OrdinalIgnoreCase);
                var app = await CreateWebApplicationAsync(args, options, includeMcp);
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

        private static StartupOptions ParseOptions(string[] args)
        {
            var builder = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true)
                .AddEnvironmentVariables();

            var switchMappings = new Dictionary<string, string>
            {
                { "--mode", "Startup:Mode" },
                { "--user", "Startup:DeveloperName" },
                { "--bind", "Startup:BindAddress" },
                { "--port", "Startup:Port" }
            };
            builder.AddCommandLine(args, switchMappings);

            var config = builder.Build();
            var options = new StartupOptions();
            config.GetSection(StartupOptions.ConfigSection).Bind(options);

            // Legacy/Simple compatibility
            if (args.Contains("both"))
            {
                options = options with { Mode = "both" };
            }
            else if (args.Contains("mcp"))
            {
                options = options with { Mode = "mcp" };
            }
            
            var bareUsername = args.FirstOrDefault(a => a != "mcp" && a != "both" && !a.StartsWith("-"));
            if (!string.IsNullOrEmpty(bareUsername) && string.IsNullOrEmpty(options.DeveloperName))
            {
                options = options with { DeveloperName = bareUsername };
            }

            return options;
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

        private static async Task<WebApplication> CreateWebApplicationAsync(string[] args, StartupOptions options, bool includeMcp)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.UseSerilog();

            if (includeMcp)
            {
                // Silence console to protect stdio for MCP
                builder.Logging.ClearProviders();
            }

            builder.WebHost.UseUrls(options.FullBindUrl);

            if (!string.IsNullOrEmpty(options.DeveloperName))
            {
                builder.Configuration["DeveloperName"] = options.DeveloperName;
            }

            // Register Services using shared Hosting project
            builder.Services.AddCodeShareCore(builder.Configuration);
            builder.Services.AddCodeShareDiscovery();
            
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            if (includeMcp)
            {
                builder.Services
                    .AddMcpServer()
                    .WithStdioServerTransport()
                    .WithToolsFromAssembly(typeof(McpTools).Assembly);
            }

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // Security Issue #4: Middleware order - Auth before Authz
            app.UseMiddleware<BearerTokenMiddleware>();
            app.UseAuthorization();
            
            // Initialize SharingService
            using (var scope = app.Services.CreateScope())
            {
                var sharingService = scope.ServiceProvider.GetRequiredService<ISharingService>();
                await sharingService.InitializeAsync();
            }

            app.MapControllers();

            return app;
        }

        private static async Task RunMcpServer(string[] args, StartupOptions options)
        {
            var builder = Host.CreateApplicationBuilder(args);
            builder.Logging.ClearProviders();
            builder.Services.AddSerilog();

            if (!string.IsNullOrEmpty(options.DeveloperName))
            {
                builder.Configuration["DeveloperName"] = options.DeveloperName;
            }

            // Register Services using shared Hosting project
            builder.Services.AddCodeShareCore(builder.Configuration);
            builder.Services.AddCodeShareDiscovery();

            builder.Services
                .AddMcpServer()
                .WithStdioServerTransport()
                .WithToolsFromAssembly(typeof(McpTools).Assembly);

            var host = builder.Build();
            await host.RunAsync();
        }
    }
}
