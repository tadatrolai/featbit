using Application.Bases;
using Application.Bases.Exceptions;
using Application.ReleaseHealth;
using Application.Services;
using Application.Services.ReleaseHealth;
using Domain.FeatureFlags;
using Domain.ReleaseHealth;
using Environment = Domain.Environments.Environment;

namespace Application.UnitTests.ReleaseHealth;

public class MetricMappingHandlerTests
{
    private const string FlagKey = "checkout";

    private readonly Mock<IFeatureFlagService> _flags = new();
    private readonly Mock<IEnvironmentService> _environments = new();
    private readonly Mock<IMetricService> _metrics = new();
    private readonly Mock<IMetricSourceBindingService> _bindings = new();
    private readonly Mock<IFlagMetricMappingService> _mappings = new();
    private readonly Environment _env = new(Guid.NewGuid(), "Dev", "dev");
    private readonly FeatureFlag _flag;
    private readonly Metric _metric;
    private readonly Guid _v1;
    private readonly FlagMetricMapping _mapping;

    public MetricMappingHandlerTests()
    {
        _flag = new FeatureFlag { Id = Guid.NewGuid(), EnvId = _env.Id, Key = FlagKey };
        _metric = Metric(_env.ProjectId);
        _v1 = _metric.CurrentVersionId;
        _mapping = new FlagMetricMapping(_env.Id, _flag.Id, _metric) { Id = Guid.NewGuid() };

        // the metric now has a second version, v2, which is current
        _metric.Update("Error rate", null, null, 2, "Failed request percentage", Contract(), Guid.NewGuid());

        _flags.Setup(x => x.GetAsync(_env.Id, FlagKey)).ReturnsAsync(_flag);
        _environments.Setup(x => x.GetAsync(_env.Id)).ReturnsAsync(_env);
        _metrics.Setup(x => x.GetAsync(_metric.Id)).ReturnsAsync(_metric);
        _mappings.Setup(x => x.GetAsync(_mapping.Id)).ReturnsAsync(_mapping);
        _mappings.Setup(x => x.GetListAsync(_env.Id, _flag.Id)).ReturnsAsync([]);
    }

    private static MetricResultContract Contract() => new()
    {
        MeasurementKind = MeasurementKinds.Ratio,
        Unit = new MetricUnit { Kind = MetricUnitKinds.Percent }
    };

    private static Metric Metric(Guid projectId) => new(
        projectId, "error_rate", "Error rate", null, null, 2, "Error percentage", Contract(), Guid.NewGuid())
    {
        Id = Guid.NewGuid()
    };

    private ValueTask<MetricMappingVm> CreateAsync(Guid metricId)
    {
        var handler = new CreateMetricMappingHandler(
            _flags.Object, _environments.Object, _metrics.Object, _mappings.Object);
        var request = new CreateMetricMapping(
            _env.Id, FlagKey, new CreateMetricMappingPayload { MetricId = metricId });

        return handler.Handle(request, CancellationToken.None);
    }

    private ValueTask<MetricMappingVm> UpgradeAsync(Guid metricVersionId)
    {
        var handler = new UpgradeMetricMappingHandler(
            _flags.Object, _metrics.Object, _bindings.Object, _mappings.Object);
        var request = new UpgradeMetricMapping(
            _env.Id, FlagKey, _mapping.Id, new UpgradeMetricMappingPayload { MetricVersionId = metricVersionId });

        return handler.Handle(request, CancellationToken.None);
    }

    private void SetupBinding(Guid metricVersionId) => _bindings
        .Setup(x => x.GetCurrentAsync(_env.Id, metricVersionId))
        .ReturnsAsync(new MetricSourceBinding { MetricVersionId = metricVersionId });

    [Fact]
    public async Task Create_UsesTheCurrentVersion_WithoutLookingForASourceBinding()
    {
        var result = await CreateAsync(_metric.Id);

        Assert.Equal(_flag.Id, result.FlagId);
        Assert.Equal(_env.Id, result.EnvId);
        Assert.Equal(_metric.Id, result.MetricId);
        Assert.Equal(_metric.CurrentVersionId, result.MetricVersionId);
        Assert.Equal(MonitoringStatuses.Enabled, result.Status);
        _mappings.Verify(x => x.AddOneAsync(It.Is<FlagMetricMapping>(m =>
            m.MetricVersionId == _metric.CurrentVersionId && m.Status == MonitoringStatuses.Enabled)), Times.Once);
    }

    [Fact]
    public async Task Create_WhenAPausedMappingUsesTheMetric_IsRejected()
    {
        _mapping.Pause();
        _mappings.Setup(x => x.GetListAsync(_env.Id, _flag.Id)).ReturnsAsync([_mapping]);

        var ex = await Assert.ThrowsAsync<BusinessException>(async () => await CreateAsync(_metric.Id));

        Assert.Equal(ErrorCodes.MetricHasBeenMapped, ex.Message);
        _mappings.Verify(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Create_MetricOfAnotherProject_IsNotFound()
    {
        var other = Metric(Guid.NewGuid());
        _metrics.Setup(x => x.GetAsync(other.Id)).ReturnsAsync(other);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await CreateAsync(other.Id));

        _mappings.Verify(x => x.AddOneAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Upgrade_VersionWithoutSourceBinding_LeavesTheMappingUnchanged()
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(async () =>
            await UpgradeAsync(_metric.CurrentVersionId));

        Assert.Equal(ErrorCodes.MetricVersionNotConnected, ex.Message);
        Assert.Equal(_v1, _mapping.MetricVersionId);
        _mappings.Verify(x => x.UpdateAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Upgrade_VersionOfAnotherMetric_IsNotFound_EvenWithASourceBinding()
    {
        var otherVersionId = Metric(_env.ProjectId).CurrentVersionId;
        SetupBinding(otherVersionId);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await UpgradeAsync(otherVersionId));

        Assert.Equal(_v1, _mapping.MetricVersionId);
        _mappings.Verify(x => x.UpdateAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
    }

    [Fact]
    public async Task Upgrade_VersionWithSourceBinding_KeepsStatusAndCreationTime()
    {
        _mapping.Pause();
        var createdAt = _mapping.CreatedAt;
        SetupBinding(_metric.CurrentVersionId);

        var result = await UpgradeAsync(_metric.CurrentVersionId);

        Assert.Equal(_mapping.Id, result.Id);
        Assert.Equal(_metric.CurrentVersionId, result.MetricVersionId);
        Assert.Equal(MonitoringStatuses.Paused, result.Status);
        Assert.Equal(createdAt, result.CreatedAt);
        _mappings.Verify(x => x.UpdateAsync(_mapping), Times.Once);
    }

    [Fact]
    public async Task MappingOfAnotherFlag_IsNotFound_AndNotChanged()
    {
        _mapping.FlagId = Guid.NewGuid();
        var pause = new PauseMetricMappingHandler(_flags.Object, _mappings.Object);
        var delete = new DeleteMetricMappingHandler(_flags.Object, _mappings.Object);

        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await pause.Handle(
            new PauseMetricMapping { EnvId = _env.Id, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await delete.Handle(
            new DeleteMetricMapping { EnvId = _env.Id, Key = FlagKey, Id = _mapping.Id }, CancellationToken.None));

        Assert.Equal(MonitoringStatuses.Enabled, _mapping.Status);
        _mappings.Verify(x => x.UpdateAsync(It.IsAny<FlagMetricMapping>()), Times.Never);
        _mappings.Verify(x => x.DeleteOneAsync(It.IsAny<Guid>()), Times.Never);
    }
}
