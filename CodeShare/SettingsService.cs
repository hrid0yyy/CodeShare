namespace CodeShare;

public class SettingsService
{
    private string _developerName;
    public event EventHandler<string>? OnNameChanged;

    public SettingsService(IConfiguration config)
    {
        _developerName = config["DeveloperName"] ?? Environment.MachineName;
    }

    public string DeveloperName
    {
        get => _developerName;
        set
        {
            if (_developerName != value)
            {
                _developerName = value;
                OnNameChanged?.Invoke(this, _developerName);
            }
        }
    }
}
