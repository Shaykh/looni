using Pnmt.Access.Application.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class EraseStudentNumberHandler
{
    public static async Task<Result> Handle(
        EraseStudentNumberCommand command,
        IAffiliationStore store,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("affiliation-request", command.RequestId);
        await store.LockRequestAsync(command.RequestId, ct).ConfigureAwait(false);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var request = await store.FindRequestAsync(command.RequestId, ct).ConfigureAwait(false);
        if (request?.StudentNumber is null
            || request.DecidedAt is not { } decidedAt
            || decidedAt >= ExpiryRules.ErasureThreshold(today))
        {
            return Result.Success();
        }

        request.EraseStudentNumber();
        audit.SetScope(request.InstitutionId);
        return Result.Success();
    }
}
