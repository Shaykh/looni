using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Infrastructure;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Écriture d'un compte, retenue jusqu'à ce que deux exécutions aient lu la même version.</summary>
public static class RenameForTestHandler
{
    public static async Task<Result> Handle(RenameForTest command, AccessDbContext db, WriteGate gate, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(gate);

        var user = await db.Users.SingleAsync(u => u.Id == command.UserId, ct);
        await gate.ArriveAsync(ct);
        db.Entry(user).Property(u => u.DisplayName).CurrentValue = command.Name;
        return Result.Success();
    }
}
