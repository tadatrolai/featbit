using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class PauseMetricMapping : IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }
}

public class PauseMetricMappingHandler(IFeatureFlagService flags, IFlagMetricMappingService mappings)
    : IRequestHandler<PauseMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(PauseMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        mapping.Pause();
        await mappings.UpdateAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
