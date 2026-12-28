using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pnmt.Audit.Application;

namespace Pnmt.Audit.Infrastructure;

/// <inheritdoc cref="IAuditPartitions"/>
public sealed class AuditPartitions(AuditDbContext db) : IAuditPartitions
{
    public async Task<bool> EnsureAsync(DateOnly month, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT audit.create_monthly_partition({month})", ct)
                .ConfigureAwait(false);
            return true;
        }
        catch (PostgresException exception) when (string.Equals(exception.SqlState, PostgresErrorCodes.CheckViolation, StringComparison.Ordinal))
        {
            return false;
        }
    }
}
