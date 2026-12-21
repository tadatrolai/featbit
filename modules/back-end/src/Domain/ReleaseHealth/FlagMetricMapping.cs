namespace Domain.ReleaseHealth;

/// <summary>
/// A feature flag's use of a metric in the flag's environment. There is at most one per flag and metric, paused ones
/// included. It stays on one metric version until it is upgraded, whatever the metric's current version becomes.
/// </summary>
public class FlagMetricMapping : AuditedEntity
{
    public Guid EnvId { get; set; }
    public Guid FlagId { get; set; }
    public Guid MetricId { get; set; }

    /// <summary>
    /// The metric version whose result definition is used. The environment's source binding is found through it.
    /// </summary>
    public Guid MetricVersionId { get; set; }

    /// <summary>
    /// One of <see cref="MonitoringStatuses"/>.
    /// </summary>
    public string Status { get; set; }

    public FlagMetricMapping()
    {
    }

    /// <summary>
    /// Makes an enabled mapping to the metric's current version.
    /// </summary>
    public FlagMetricMapping(Guid envId, Guid flagId, Metric metric)
    {
        EnvId = envId;
        FlagId = flagId;
        MetricId = metric.Id;
        MetricVersionId = metric.CurrentVersionId;
        Status = MonitoringStatuses.Enabled;
    }

    public void Pause()
    {
        Status = MonitoringStatuses.Paused;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Resume()
    {
        Status = MonitoringStatuses.Enabled;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Moves the mapping to another version of its metric. The status is kept.
    /// </summary>
    public void Upgrade(Guid metricVersionId)
    {
        MetricVersionId = metricVersionId;
        UpdatedAt = DateTime.UtcNow;
    }
}
