using Domain.ReleaseHealth;

namespace Domain.UnitTests.ReleaseHealth;

public class FlagMetricMappingTests
{
    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private static Metric Metric() => new(
        Guid.NewGuid(), "error_rate", "Error rate", null, null, 2, "Error percentage", Contract(), Guid.NewGuid())
    {
        Id = Guid.NewGuid()
    };

    [Fact]
    public void NewMapping_IsEnabledOnTheCurrentVersion_AndKeepsItWhenTheMetricAddsOne()
    {
        var metric = Metric();
        var v1 = metric.CurrentVersionId;
        var mapping = new FlagMetricMapping(Guid.NewGuid(), Guid.NewGuid(), metric);

        metric.Update("Error rate", null, null, 2, "Failed request percentage", Contract(), Guid.NewGuid());

        Assert.NotEqual(v1, metric.CurrentVersionId);
        Assert.True(metric.HasVersion(v1) && metric.HasVersion(metric.CurrentVersionId));
        Assert.False(metric.HasVersion(Metric().CurrentVersionId));
        Assert.Equal(metric.Id, mapping.MetricId);
        Assert.Equal(v1, mapping.MetricVersionId);
        Assert.Equal(MonitoringStatuses.Enabled, mapping.Status);
    }

    [Fact]
    public void PauseAndResume_ChangeOnlyTheStatus()
    {
        var mapping = new FlagMetricMapping(Guid.NewGuid(), Guid.NewGuid(), Metric());
        var (versionId, createdAt) = (mapping.MetricVersionId, mapping.CreatedAt);

        mapping.Pause();
        Assert.Equal(MonitoringStatuses.Paused, mapping.Status);
        mapping.Resume();
        Assert.Equal(MonitoringStatuses.Enabled, mapping.Status);

        Assert.Equal(versionId, mapping.MetricVersionId);
        Assert.Equal(createdAt, mapping.CreatedAt);
    }

    [Fact]
    public void Upgrade_KeepsTheStatusAndCreationTime()
    {
        var mapping = new FlagMetricMapping(Guid.NewGuid(), Guid.NewGuid(), Metric());
        var createdAt = mapping.CreatedAt;
        var targetVersionId = Guid.NewGuid();
        mapping.Pause();

        mapping.Upgrade(targetVersionId);

        Assert.Equal(targetVersionId, mapping.MetricVersionId);
        Assert.Equal(MonitoringStatuses.Paused, mapping.Status);
        Assert.Equal(createdAt, mapping.CreatedAt);
    }
}
