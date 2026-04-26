namespace CodeShare.Hosting
{
    public record StartupOptions
    {
        public const string ConfigSection = "Startup";

        public string Mode { get; init; } = "web"; // web, mcp, both
        public string? DeveloperName { get; init; }
        public string BindAddress { get; init; } = "127.0.0.1";
        public int Port { get; init; } = 8000;

        public string FullBindUrl => $"http://{BindAddress}:{Port}";
    }
}
