using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>Comptes et affectations écrits directement en base, faute de cas d'usage avant la Task 10.</summary>
public static class AccessSeed
{
    /// <summary>Compte actif avec les affectations données.</summary>
    /// <returns>Identifiant du profil.</returns>
    public static async Task<Guid> AddUserAsync(
        IServiceProvider services, string externalId, params SubjectAssignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        var now = DateTimeOffset.UtcNow;
        var user = UserProfile.Create(externalId, $"{externalId}@seed.test.invalid", "Compte de test", now);
        db.Users.Add(user);
        db.RoleAssignments.AddRange(assignments.Select(assignment => RoleAssignment.Grant(
            user.Id, assignment.Role, assignment.ScopeUnitId, grantedBy: null, endDate: null, now)));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user.Id;
    }

    /// <summary>Exécute une écriture SQL, comme le ferait un cas d'usage.</summary>
    public static async Task<int> ExecuteAsync(IServiceProvider services, FormattableString sql)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        return await db.Database.ExecuteSqlAsync(sql, TestContext.Current.CancellationToken);
    }
}
