using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Access.Infrastructure.Configurations;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Wolverine.EntityFrameworkCore;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Lecture du sujet et création du profil à la première connexion. Singleton qui ouvre sa propre portée : rien
/// n'est suivi par le <c>DbContext</c> de la requête.
/// </summary>
public sealed partial class SubjectStore(
    IServiceScopeFactory scopes,
    IOrganizationModule organization,
    TimeProvider clock,
    ILogger<SubjectStore> logger)
{
    private const int Attempts = 3;
    private const int UserAgentMaxLength = 512;

    /// <summary>
    /// Durée maximale d'une lecture du sujet. Une lecture commencée avant une révocation peut remettre l'ancien droit
    /// en cache après son invalidation : sous 10 s, ajoutées aux 50 s du cache, le droit ne survit pas 60 s (US-007).
    /// </summary>
    public static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(8);

    public async Task<SubjectSnapshot> LoadAsync(string externalId, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(LoadTimeout);
        return await ReadAsync(externalId, deadline.Token).ConfigureAwait(false);
    }

    private async Task<SubjectSnapshot> ReadAsync(string externalId, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
            var user = await db.Users.AsNoTracking()
                .Where(u => u.ExternalId == externalId)
                .Select(u => new { u.Id, u.Status, u.AccountEndDate, u.LastLoginAt, u.MfaLoginAt })
                .SingleOrDefaultAsync(ct)
                .ConfigureAwait(false);
            if (user is null)
            {
                return SubjectSnapshot.Unknown;
            }

            var assignments = await db.RoleAssignments.AsNoTracking()
                .Where(a => a.UserId == user.Id && a.RevokedAt == null)
                .Select(a => new SnapshotAssignment(a.Role, a.ScopeUnitId, a.EndDate))
                .ToArrayAsync(ct)
                .ConfigureAwait(false);
            var affiliations = await db.Affiliations.AsNoTracking()
                .Where(a => a.UserId == user.Id && a.RevokedAt == null)
                .ToListAsync(ct)
                .ConfigureAwait(false);

            // Établissement des seuls rôles de gestion : il fonde l'affiliation implicite (RG-037).
            var units = assignments
                .Where(a => a.ScopeUnitId is not null && ImplicitAffiliations.IsManagementRole(a.Role))
                .Select(a => a.ScopeUnitId!.Value)
                .Distinct()
                .ToArray();
            if (units.Length > 0)
            {
                var institutions = await organization.GetInstitutionIdsAsync(units, ct).ConfigureAwait(false);
                assignments = [.. assignments.Select(a =>
                    a.ScopeUnitId is { } unit && institutions.TryGetValue(unit, out var institution)
                        ? a with { InstitutionId = institution }
                        : a)];
            }

            return new SubjectSnapshot(
                user.Id,
                user.Status == UserStatus.Active,
                user.AccountEndDate,
                assignments,
                [.. affiliations.Select(a => new SnapshotAffiliation(
                    a.InstitutionId, Codes.Of(a.Status), Codes.Of(a.Source), a.StartDate, a.EndDate))],
                user.LastLoginAt,
                user.MfaLoginAt is not null);
        }
    }

    /// <summary>Date la première connexion avec second facteur ; sans effet ensuite (RG-027).</summary>
    public async Task RecordSecondFactorAsync(Guid userId, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var now = clock.GetUtcNow();
            await scope.ServiceProvider.GetRequiredService<AccessDbContext>().Users
                .Where(u => u.Id == userId && u.MfaLoginAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.MfaLoginAt, now), ct)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Crée le profil avec <c>reader</c> et <c>depositor</c> (RG-020) s'il n'existe pas ; idempotent sous accès
    /// concurrents. Un courriel déjà porté par un autre <c>sub</c> n'est jamais rattaché : ce serait laisser un
    /// compte d'identité neuf prendre le contrôle d'un profil existant.
    /// </summary>
    /// <returns>Vrai si un profil existe pour ce <c>sub</c>.</returns>
    public async Task<bool> EnsureProfileAsync(string externalId, string email, string displayName, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryEnsureProfileAsync(externalId, email, displayName, ct).ConfigureAwait(false);
            }
            catch (DbUpdateException exception) when (
                attempt < Attempts
                && exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Courriel pris entre la lecture et l'écriture : la tentative suivante le constate.
            }
        }
    }

    private async Task<bool> TryEnsureProfileAsync(
        string externalId, string email, string displayName, CancellationToken ct)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
            var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                // Les premières requêtes simultanées d'un même compte passent l'une après l'autre.
                var key = "access.subject:" + externalId;
                await db.Database
                    .ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct)
                    .ConfigureAwait(false);

                var owners = await db.Users.AsNoTracking()
                    .Where(u => u.ExternalId == externalId || u.Email == email)
                    .Select(u => new { u.Id, u.ExternalId })
                    .ToListAsync(ct)
                    .ConfigureAwait(false);
                if (owners.Exists(owner => string.Equals(owner.ExternalId, externalId, StringComparison.Ordinal)))
                {
                    return true;
                }

                if (owners.Count > 0)
                {
                    LogEmailConflict(logger, owners[0].Id);
                    return false;
                }

                var now = clock.GetUtcNow();
                var profile = UserProfile.Create(externalId, email, displayName, now);
                db.Users.Add(profile);
                db.RoleAssignments.AddRange(
                    RoleAssignment.Grant(profile.Id, Role.Reader, scopeUnitId: null, grantedBy: null, endDate: null, now),
                    RoleAssignment.Grant(profile.Id, Role.Depositor, scopeUnitId: null, grantedBy: null, endDate: null, now));

                // Hors d'un handler : l'Outbox de Wolverine enregistre le message d'audit dans cette transaction.
                // Aucun événement : ces rôles sont ceux de tout compte (RG-020).
                var outbox = scope.ServiceProvider.GetRequiredService<IDbContextOutbox>();
                outbox.Enroll(db);
                await outbox.PublishAsync(FirstSignInEntry(
                    profile.Id, now, scope.ServiceProvider.GetService<IHttpContextAccessor>()?.HttpContext))
                    .ConfigureAwait(false);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                await transaction.CommitAsync(ct).ConfigureAwait(false);
                await outbox.FlushOutgoingMessagesAsync().ConfigureAwait(false);
                return true;
            }
        }
    }

    private static RecordAuditEntry FirstSignInEntry(Guid userId, DateTimeOffset now, HttpContext? request) =>
        Entry("access.first-sign-in", userId, now, request) with
        {
            ActorRoles = [Role.Reader, Role.Depositor],
            ResourceType = "user",
            ResourceId = userId,
            After = $$"""{"roles":["{{Role.Reader}}","{{Role.Depositor}}"]}""",
        };

    /// <summary>Entrée d'audit d'une écriture faite à la connexion, hors de tout endpoint : l'acteur est le titulaire.</summary>
    internal static RecordAuditEntry Entry(string action, Guid userId, DateTimeOffset now, HttpContext? request)
    {
        var userAgent = request?.Request.Headers.UserAgent.ToString();
        return new RecordAuditEntry
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = now,
            Action = action,
            ActorUserId = userId,
            Ip = request?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = string.IsNullOrEmpty(userAgent)
                ? null
                : userAgent[..Math.Min(userAgent.Length, UserAgentMaxLength)],
            CorrelationId = Activity.Current?.Id ?? Guid.CreateVersion7().ToString(),
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "First sign-in refused: the email of the token belongs to another account (user {UserId})")]
    private static partial void LogEmailConflict(ILogger logger, Guid userId);
}
