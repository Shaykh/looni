using Microsoft.Extensions.Options;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Infrastructure;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Api.Commands;

/// <summary>
/// <c>Pnmt.Api --seed-demo</c> : sème le jeu de démonstration (<see cref="DemoDataset"/>) par les commandes
/// applicatives, puis s'arrête. Rejouable : ce qui existe n'est pas modifié ; un jeu complet (tous les comptes, avec
/// leur mot de passe) n'est plus touché, même si ses établissements ou unités ont été renommés.
/// </summary>
internal static partial class SeedDemoCommand
{
    public const string Argument = "--seed-demo";

    private const int Failed = 1;
    private const int SyncPending = 2;

    private static readonly TimeSpan SyncTimeout = TimeSpan.FromSeconds(60);

    /// <returns>
    /// 0 : jeu en place ; 1 : refus (rien n'est écrit) ou échec (relancer après correction) ; 2 : un compte n'est pas
    /// encore recopié chez le fournisseur d'identité (relancer).
    /// </returns>
    public static async Task<int> RunAsync(WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedDemoCommand).FullName!);
        var (settings, refusal) = SeedSettings.Read(app.Configuration);
        if (settings is null)
        {
            LogRefused(logger, refusal!);
            return Failed;
        }

        app.Services.GetRequiredService<IdentitySyncMonitor>().Track();
        try
        {
            await app.StartAsync().ConfigureAwait(false);
            try
            {
                return await SeedAsync(app.Services, settings, logger, app.Lifetime.ApplicationStopping).ConfigureAwait(false);
            }
            finally
            {
                await app.StopAsync().ConfigureAwait(false);
            }
        }
        catch (SeedException exception)
        {
            LogStepFailed(logger, exception.Step, exception.Code);
            return exception.ExitCode;
        }
        catch (OptionsValidationException exception)
        {
            LogRefused(logger, string.Join(" ", exception.Failures));
            return Failed;
        }
        catch (Exception exception)
        {
            // Le type seul : un message d'exception pourrait reprendre une valeur saisie.
            LogFailed(logger, exception.GetType().Name);
            return Failed;
        }
    }

    private static async Task<int> SeedAsync(
        IServiceProvider services, SeedSettings settings, ILogger logger, CancellationToken ct)
    {
        var credentials = services.GetRequiredService<ISeedCredentials>();
        var existing = new Dictionary<string, UserProfile>(StringComparer.Ordinal);
        var completed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var account in DemoDataset.Accounts)
        {
            var profile = await InScopeAsync(services, scope => scope.GetRequiredService<IUserAccounts>()
                .FindByEmailAsync(account.Email, ct)).ConfigureAwait(false);
            if (profile is null)
            {
                continue;
            }

            existing.Add(account.Key, profile);
            if (Value(await credentials.HasPasswordAsync(profile.ExternalId, ct).ConfigureAwait(false), account.Key))
            {
                completed.Add(account.Key);
            }
        }

        if (completed.Count == DemoDataset.Accounts.Count)
        {
            LogAlreadySeeded(logger, completed.Count);
            return 0;
        }

        // Les comptes sont créés après le référentiel : s'ils existent tous, il n'est pas repris.
        var units = existing.Count == DemoDataset.Accounts.Count
            ? []
            : await SeedReferenceDataAsync(services, ct).ConfigureAwait(false);

        foreach (var account in DemoDataset.Accounts.Where(account => !completed.Contains(account.Key)))
        {
            var password = string.Equals(account.Role, Role.NationalAdmin, StringComparison.Ordinal)
                ? settings.NationalAdminPassword
                : settings.AccountPassword;
            var (userId, externalId) = existing.TryGetValue(account.Key, out var profile)
                ? await ResumeAccountAsync(services, profile).ConfigureAwait(false)
                : await CreateAccountAsync(services, account, units, ct).ConfigureAwait(false);

            // Le compte est d'abord activé et doté de ses rôles (D3), puis reçoit son mot de passe.
            try
            {
                await services.GetRequiredService<IdentitySyncMonitor>().WaitAsync(userId, SyncTimeout, ct)
                    .ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                throw new SeedException(account.Key, "identity.sync-pending", SyncPending);
            }

            Ensure(await credentials.SetPasswordAsync(externalId, password, ct).ConfigureAwait(false), account.Key);
            LogAccountSeeded(logger, account.Key, userId);
        }

        LogSeeded(logger, DemoDataset.Accounts.Count);
        return 0;
    }

    private static async Task<(Guid UserId, string ExternalId)> ResumeAccountAsync(
        IServiceProvider services, UserProfile profile)
    {
        await InScopeAsync(services, async scope =>
        {
            await scope.GetRequiredService<IIdentitySync>().RequestAsync(profile.Id).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);

        return (profile.Id, profile.ExternalId);
    }

    private static async Task<(Guid UserId, string ExternalId)> CreateAccountAsync(
        IServiceProvider services, DemoAccount account, Dictionary<string, Guid> units, CancellationToken ct)
    {
        var provider = string.Equals(account.Role, Role.DigitizationProvider, StringComparison.Ordinal);
        var today = DateOnly.FromDateTime(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        var command = new CreateUserCommand(
            account.Email,
            account.DisplayName,
            provider ? DemoDataset.ProviderCompany : null,
            provider ? today.AddYears(1) : null,
            [new RoleInput(account.Role, account.ScopeKey is { } key ? units[key] : null)])
        {
            SendActivation = false,
        };

        var created = Value(
            await InScopeAsync(services, scope => scope.GetRequiredService<AccessCommandRunner>().CreateAsync(command, ct))
                .ConfigureAwait(false),
            account.Key);
        return (created.UserId, created.ExternalId);
    }

    /// <summary>Établissements, unités et disciplines manquants ; identifiants des unités par repère.</summary>
    private static async Task<Dictionary<string, Guid>> SeedReferenceDataAsync(
        IServiceProvider services, CancellationToken ct)
    {
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var institution in DemoDataset.Institutions)
        {
            var roots = await ListUnitsAsync(services, rootsOnly: true, ct).ConfigureAwait(false);
            var root = roots.Where(unit => Matches(unit, institution.Name, institution.Acronym))
                    .Select(unit => (Guid?)unit.Id).FirstOrDefault()
                ?? Value(
                    await SendAsync<OrganizationUnitDto>(
                        services,
                        new CreateInstitutionCommand(
                            institution.Name,
                            institution.Acronym,
                            institution.Type,
                            institution.Sector,
                            City: null,
                            Website: null,
                            institution.EmailDomains),
                        ct).ConfigureAwait(false),
                    institution.Key).Id;
            ids.Add(institution.Key, root);

            foreach (var unit in institution.Units)
            {
                var all = await ListUnitsAsync(services, rootsOnly: false, ct).ConfigureAwait(false);
                var id = all.Where(
                        found => found.InstitutionId == root && found.Id != root && Matches(found, unit.Name, unit.Acronym))
                        .Select(found => (Guid?)found.Id).FirstOrDefault()
                    ?? Value(
                        await SendAsync<OrganizationUnitDto>(
                            services,
                            new CreateOrganizationUnitCommand(
                                ids[unit.ParentKey ?? institution.Key], unit.Type, unit.Name, unit.Acronym, ValidFrom: null),
                            ct).ConfigureAwait(false),
                        unit.Key).Id;
                ids.Add(unit.Key, id);
            }
        }

        await SeedDisciplinesAsync(services, ct).ConfigureAwait(false);
        return ids;
    }

    private static async Task SeedDisciplinesAsync(IServiceProvider services, CancellationToken ct)
    {
        var found = await InScopeAsync(services, scope => scope.GetRequiredService<IDisciplineStore>()
            .ListAsync(activeOnly: false, ct)).ConfigureAwait(false);
        var ids = found.ToDictionary(discipline => discipline.Code, discipline => discipline.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var discipline in DemoDataset.Disciplines.Where(discipline => !ids.ContainsKey(discipline.Code)))
        {
            var created = Value(
                await SendAsync<DisciplineDto>(
                    services,
                    new CreateDisciplineCommand(
                        discipline.ParentCode is { } parent ? ids[parent] : null,
                        discipline.Code,
                        discipline.Label,
                        Active: true),
                    ct).ConfigureAwait(false),
                discipline.Code);
            ids.Add(discipline.Code, created.Id);
        }
    }

    private static async Task<IReadOnlyList<(Guid Id, Guid InstitutionId, string Name, string? Acronym)>> ListUnitsAsync(
        IServiceProvider services, bool rootsOnly, CancellationToken ct)
    {
        var units = await InScopeAsync(services, scope => scope.GetRequiredService<IUnitStore>()
            .ListAsync(new UnitFilter(ParentId: null, rootsOnly, Type: null, IncludeInactive: true), ct)).ConfigureAwait(false);
        return [.. units.Select(unit => (unit.Id, unit.InstitutionId, unit.Name, unit.Acronym))];
    }

    // Le nom ou le sigle suffit : un recetteur peut avoir changé l'un des deux.
    private static bool Matches((Guid Id, Guid InstitutionId, string Name, string? Acronym) unit, string name, string acronym) =>
        string.Equals(unit.Name, name, StringComparison.OrdinalIgnoreCase)
        || string.Equals(unit.Acronym, acronym, StringComparison.OrdinalIgnoreCase);

    // Comme les endpoints : la violation d'unicité est traduite autour du bus.
    private static Task<Result<T>> SendAsync<T>(IServiceProvider services, object command, CancellationToken ct) =>
        InScopeAsync(services, scope => UniqueViolation.GuardAsync(
            () => scope.GetRequiredService<IMessageBus>().InvokeAsync<Result<T>>(command, ct),
            OrganizationConstraints.Errors));

    private static async Task<T> InScopeAsync<T>(IServiceProvider services, Func<IServiceProvider, Task<T>> action)
    {
        var scope = services.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            return await action(scope.ServiceProvider).ConfigureAwait(false);
        }
    }

    private static T Value<T>(Result<T> result, string step) =>
        result.IsSuccess ? result.Value : throw new SeedException(step, result.Error.Code, Failed);

    private static void Ensure(Result result, string step)
    {
        if (result.IsFailure)
        {
            throw new SeedException(step, result.Error.Code, Failed);
        }
    }

    private sealed class SeedException(string step, string code, int exitCode) : Exception(code)
    {
        public string Step { get; } = step;

        public string Code { get; } = code;

        public int ExitCode { get; } = exitCode;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo seed refused, nothing written: {Reason}")]
    private static partial void LogRefused(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo seed stopped at {Step} ({Code}); fix the cause and run it again")]
    private static partial void LogStepFailed(ILogger logger, string step, string code);

    [LoggerMessage(Level = LogLevel.Error, Message = "Demo seed failed ({Error})")]
    private static partial void LogFailed(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo account {Key} seeded ({UserId})")]
    private static partial void LogAccountSeeded(ILogger logger, string key, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data already in place ({Count} accounts), nothing changed")]
    private static partial void LogAlreadySeeded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data seeded ({Count} accounts)")]
    private static partial void LogSeeded(ILogger logger, int count);
}
