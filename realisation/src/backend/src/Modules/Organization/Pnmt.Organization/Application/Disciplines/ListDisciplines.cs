// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Disciplines;

/// <summary><c>listDisciplines</c> : actives seulement sans authentification.</summary>
public sealed record ListDisciplinesQuery(bool ActiveOnly);

public static class ListDisciplinesHandler
{
    public static async Task<Result<DisciplineDto[]>> Handle(
        ListDisciplinesQuery query, IDisciplineStore disciplines, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(disciplines);

        var found = await disciplines.ListAsync(query.ActiveOnly, ct).ConfigureAwait(false);
        return found.Select(DisciplineDto.From).ToArray();
    }
}
