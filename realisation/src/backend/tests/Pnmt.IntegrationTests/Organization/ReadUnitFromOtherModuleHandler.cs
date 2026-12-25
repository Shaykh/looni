using Pnmt.IntegrationTests.Platform;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>Handler d'un autre module : son propre contexte et la façade du référentiel.</summary>
public static class ReadUnitFromOtherModuleHandler
{
    public static async Task<Result> Handle(
        ReadUnitFromOtherModule command, LedgerDbContext db, IOrganizationModule organization, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(organization);

        var unit = await organization.GetUnitAsync(command.UnitId, ct);
        db.Entries.Add(new LedgerEntry { Id = command.EntryId, Code = command.EntryId.ToString("N"), OwnerLabel = unit!.Name });
        return Result.Success();
    }
}
