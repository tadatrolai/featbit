namespace Domain.ReleaseHealth;

public class MonitoringStatuses
{
    public const string Enabled = "enabled";
    public const string Paused = "paused";

    public static readonly string[] All = [Enabled, Paused];

    public static bool IsDefined(string status) => All.Contains(status);
}
