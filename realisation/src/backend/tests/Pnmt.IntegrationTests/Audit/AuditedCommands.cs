// Les commandes d'essai de l'audit sont regroupées dans un seul fichier.
#pragma warning disable MA0048
using FluentValidation;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.IntegrationTests.Platform;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>Commande avec base de données ; <see cref="Mode"/> choisit l'issue.</summary>
[Audited(Action)]
public sealed record AuditedRecord(Guid Id, string Code, string Mode = AuditedRecord.Succeed, Guid? ScopeUnitId = null)
{
    public const string Action = "test.record-entry";

    public const string Succeed = "succeed";
    public const string Deny = "deny";
    public const string Fail = "fail";
    public const string Throw = "throw";
    public const string ScalarState = "scalar-state";

    /// <summary>Code qu'un déclencheur différé refuse à la validation de la transaction.</summary>
    public const string RejectedAtCommit = "rejected-at-commit";
}

public sealed class AuditedRecordValidator : AbstractValidator<AuditedRecord>
{
    public AuditedRecordValidator() => RuleFor(command => command.Code).NotEmpty();
}

public static class AuditedRecordHandler
{
    public const string Secret = "S3cret-value";

    public static async Task<Result> Handle(
        AuditedRecord command,
        LedgerDbContext db,
        IAuditContext audit,
        IIntegrationEventPublisher events,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(events);

        audit.SetResource("ledger-entry", command.Id);
        audit.SetScope(command.ScopeUnitId);
        if (string.Equals(command.Mode, AuditedRecord.Deny, StringComparison.Ordinal))
        {
            return new Error(ErrorCodes.AccessOutOfScope, "Hors portée.", ErrorCategory.Forbidden);
        }

        if (string.Equals(command.Mode, AuditedRecord.ScalarState, StringComparison.Ordinal))
        {
            audit.SetAfter(Secret);
        }

        var entry = new LedgerEntry { Id = command.Id, Code = command.Code, OwnerLabel = "label" };
        audit.SetBefore(new
        {
            entry.Code,
            Password = Secret,
            StudentNumber = Secret,
            Nested = new { refresh_token = Secret, ClientSecret = Secret, Items = new[] { new { ApiKey = Secret } } },
            Header = "Bearer " + Secret,
            Values = new[] { "eyJhbGciOiJub25lIn0." + Secret + ".signature" },
        });
        db.Entries.Add(entry);
        audit.SetAfter(new { entry.Code, entry.OwnerLabel });
        await events.PublishAsync(new EntryRecordedV1(command.Id), ct: ct);

        return command.Mode switch
        {
            AuditedRecord.Fail => new Error(ErrorCodes.OrganizationDuplicate, "Déjà pris.", ErrorCategory.Conflict),
            AuditedRecord.Throw => throw new InvalidOperationException("Handler failure."),
            _ => Result.Success(),
        };
    }
}

/// <summary>Commande sans base de données, qui renvoie une valeur.</summary>
[Audited("test.ping")]
public sealed record AuditedPing(Guid Id, bool Fail = false);

public static class AuditedPingHandler
{
    public static Result<Guid> Handle(AuditedPing command, IAuditContext audit)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(audit);

        audit.SetResource("ping", command.Id);
        audit.SetAfter(new { command.Id });
        return command.Fail
            ? new Error(ErrorCodes.OrganizationDuplicate, "Déjà pris.", ErrorCategory.Conflict)
            : command.Id;
    }
}

/// <summary>Commande sans résultat.</summary>
[Audited("test.notify")]
public sealed record AuditedNotify(Guid Id, bool Throw = false);

public static class AuditedNotifyHandler
{
    public static Task Handle(AuditedNotify command, IAuditContext audit)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(audit);

        audit.SetResource("notification", command.Id);
        return command.Throw
            ? Task.FromException(new InvalidOperationException("Handler failure."))
            : Task.CompletedTask;
    }
}
