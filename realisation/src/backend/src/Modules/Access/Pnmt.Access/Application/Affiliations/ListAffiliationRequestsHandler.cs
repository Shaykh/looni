using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class ListAffiliationRequestsHandler
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public static async Task<Result<AffiliationRequestPage>> Handle(
        ListAffiliationRequestsQuery query, IAffiliationDirectory directory, CancellationToken ct)
    {
        // Le contrat ne déclare pas de 400 : les bornes sont appliquées, un statut inconnu donne une page vide.
        var page = Math.Max(query.Page ?? 1, 1);
        var pageSize = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, MaxPageSize);
        return await directory
            .ListAsync(query.Status ?? AffiliationCodes.Pending, page, pageSize, ct)
            .ConfigureAwait(false);
    }
}
