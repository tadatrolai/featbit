using Application.Bases;
using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class CreateMetricMappingPayload
{
    /// <summary>
    /// A metric of the environment's project. The mapping uses the metric's current version.
    /// </summary>
    public Guid MetricId { get; set; }
}

public class CreateMetricMapping : CreateMetricMappingPayload, IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }

    public CreateMetricMapping(Guid envId, string key, CreateMetricMappingPayload payload)
    {
        EnvId = envId;
        Key = key;
        MetricId = payload.MetricId;
    }
}

public class CreateMetricMappingValidator : AbstractValidator<CreateMetricMapping>
{
    public CreateMetricMappingValidator()
    {
        RuleFor(x => x.MetricId)
            .NotEmpty().WithErrorCode(ErrorCodes.Required("metricId"));
    }
}

public class CreateMetricMappingHandler(
    IFeatureFlagService flags,
    IEnvironmentService environments,
    IMetricService metrics,
    IFlagMetricMappingService mappings) : IRequestHandler<CreateMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(CreateMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var env = await environments.GetAsync(flag.EnvId);
        var metric = await metrics.GetAsync(request.MetricId);
        if (metric.ProjectId != env.ProjectId)
        {
            throw new EntityNotFoundException(nameof(Metric), request.MetricId.ToString());
        }

        var existing = await mappings.GetListAsync(flag.EnvId, flag.Id);
        if (existing.Any(x => x.MetricId == metric.Id))
        {
            throw new BusinessException(ErrorCodes.MetricHasBeenMapped);
        }

        var mapping = new FlagMetricMapping(flag.EnvId, flag.Id, metric);
        await mappings.AddOneAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
