using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Effacement des numéros d'étudiant 30 jours après la décision (RG-039).</summary>
public sealed class StudentNumberErasureJob(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger<StudentNumberErasureJob> logger) : ExpiryJob(scopes, configuration, lifetime, clock, logger)
{
    public override string Name => "student-number-erasure";

    protected override Task<int> RunAsync(DateOnly today, CancellationToken ct) => EachAsync(
        (store, after, token) => store.StudentNumbersToEraseAsync(today, after, token),
        (services, item, token) => InvokeAsync(services, new EraseStudentNumberCommand(item.Id), token),
        ct);
}
