using Application.Bases.Exceptions;
using Application.Services.ReleaseHealth;
using Domain.ReleaseHealth;

namespace Application.ReleaseHealth;

public class ResumeMetricMapping : IRequest<MetricMappingVm>
{
    public Guid EnvId { get; set; }
    public string Key { get; set; }
    public Guid Id { get; set; }
}

public class ResumeMetricMappingHandler(IFeatureFlagService flags, IFlagMetricMappingService mappings)
    : IRequestHandler<ResumeMetricMapping, MetricMappingVm>
{
    public async ValueTask<MetricMappingVm> Handle(ResumeMetricMapping request, CancellationToken cancellationToken)
    {
        var flag = await flags.GetAsync(request.EnvId, request.Key);
        var mapping = await mappings.GetAsync(request.Id);
        if (mapping.FlagId != flag.Id)
        {
            throw new EntityNotFoundException(nameof(FlagMetricMapping), request.Id.ToString());
        }

        mapping.Resume();
        await mappings.UpdateAsync(mapping);

        return new MetricMappingVm(mapping);
    }
}
