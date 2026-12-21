using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class UpgradeMetricMappingPayload
{
    /// <summary>
    /// A version of the mapped metric that has a source binding in the environment.
    /// </summary>
    public Guid MetricVersionId { get; set; }
}

public class UpgradeMetricMapping : UpgradeMetricMappingPayload, IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }

    public UpgradeMetricMapping(Guid envId, string key, Guid id, UpgradeMetricMappingPayload payload)
    {
        EnvId = envId;
        Key = key;
        Id = id;
        MetricVersionId = payload.MetricVersionId;
    }
}

public class UpgradeMetricMappingValidator : AbstractValidator<UpgradeMetricMapping>
{
    public UpgradeMetricMappingValidator()
    {
        RuleFor(x => x.MetricVersionId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricVersionId"));
    }
}

public class UpgradeMetricMappingHandler(
    IFeatureFlagService flags,
    IMetricService metrics,
    IMetricSourceBindingService bindings,
    IFlagMetricMappingService mappings) : IRequestHandler<UpgradeMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(UpgradeMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        if (mapping.MetricVersionId == request.MetricVersionId)
        {
            return new MetricMappingVm(mapping);
        }

        var metric = await metrics.GetAsync(mapping.MetricId);
        if (!metric.HasVersion(request.MetricVersionId))
        {
            throw new EntityNotFoundException(nameof(MetricVersion), request.MetricVersionId.ToString());
        }

        var binding = await bindings.GetCurrentAsync(mapping.EnvId, request.MetricVersionId);
        if (binding == null)
        {
            throw new BusinessException(ErrorCodes.MetricVersionNotConnected);
        }

        mapping.Upgrade(request.MetricVersionId);
        await mappings.UpdateAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
