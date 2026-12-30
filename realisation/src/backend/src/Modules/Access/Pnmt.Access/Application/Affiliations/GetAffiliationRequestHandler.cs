using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class GetAffiliationRequestHandler
{
    public static async Task<Result<AffiliationRequestDto>> Handle(
        GetAffiliationRequestQuery query, IAffiliationDirectory directory, CancellationToken ct)
    {
        var request = await directory.FindManagedAsync(query.RequestId, ct).ConfigureAwait(false);
        return request is null ? AccessErrors.AffiliationRequestNotFound : request;
    }
}
