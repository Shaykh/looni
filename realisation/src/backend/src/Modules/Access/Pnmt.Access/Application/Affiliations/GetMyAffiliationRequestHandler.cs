using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class GetMyAffiliationRequestHandler
{
    public static async Task<Result<AffiliationRequestDto>> Handle(
        GetMyAffiliationRequestQuery query, IAffiliationDirectory directory, ICurrentUser user, CancellationToken ct)
    {
        var requests = await directory.ForRequesterAsync(user.UserId!.Value, query.RequestId, ct).ConfigureAwait(false);
        return requests.Count == 0 ? AccessErrors.AffiliationRequestNotFound : requests[0];
    }
}
