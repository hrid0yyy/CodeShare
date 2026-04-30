using CodeShare.Interfaces;
using Makaretu.Dns;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace CodeShare.Infrastructure;

public class DiscoveryService : IDiscoveryService
{
    private MulticastService? _mdns;
    private ServiceDiscovery? _discovery;
    private ServiceProfile? _service;
    private readonly ISettingsService _settings;
    private readonly ILogger<DiscoveryService> _logger;

    public DiscoveryService(ISettingsService settings, ILogger<DiscoveryService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _settings.OnNameChanged += HandleNameChanged;
        try
        {
            StartAdvertising();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start initial mDNS advertising.");
        }
        return Task.CompletedTask;
    }

    private void StartAdvertising()
    {
        try
        {
            StopAdvertising();

            _mdns = new MulticastService(filter: nics => nics
                .Where(nic => nic.OperationalStatus == OperationalStatus.Up)
                .Where(nic => nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Where(nic => !nic.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
                .Where(nic => !nic.Description.Contains("Pseudo", StringComparison.OrdinalIgnoreCase))
                .Where(nic => !nic.Description.Contains("WSL", StringComparison.OrdinalIgnoreCase))
                .Where(nic => !nic.Description.Contains("vEthernet", StringComparison.OrdinalIgnoreCase))
            );

            _discovery = new ServiceDiscovery(_mdns);

            _service = new ServiceProfile(
                instanceName: _settings.DeveloperName,
                serviceName: "_codeshare._tcp",
                port: 8000);

            _service.AddProperty("app", "CodeShare_Dropzone");
            _service.AddProperty("user", _settings.DeveloperName.ToLowerInvariant());

            _discovery.Advertise(_service);
            _mdns.Start();
            _logger.LogInformation("mDNS Advertising started for user: {User}", _settings.DeveloperName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start mDNS advertising.");
            // Don't rethrow to avoid crashing the whole application, but it's a major failure.
        }
    }

    private void StopAdvertising()
    {
        if (_discovery is not null)
        {
            if (_service is not null)
            {
                _discovery.Unadvertise(_service);
            }

            _discovery.Dispose();
            _discovery = null;
        }

        _mdns?.Stop();
        _mdns?.Dispose();
        _mdns = null;
    }

    private void HandleNameChanged(object? sender, string newName)
    {
        StartAdvertising();
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _settings.OnNameChanged -= HandleNameChanged;
        StopAdvertising();
        return Task.CompletedTask;
    }
}
