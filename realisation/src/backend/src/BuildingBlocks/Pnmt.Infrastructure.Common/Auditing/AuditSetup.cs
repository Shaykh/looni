using Wolverine;

namespace Pnmt.Infrastructure.Common.Auditing;

public static class AuditSetup
{
    /// <summary>File locale durable des messages d'audit.</summary>
    public const string Queue = "audit";

    /// <summary>Branche l'audit des commandes et sa file ; appelé par <c>AddAuditModule</c>.</summary>
    public static WolverineOptions UsePnmtAudit(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Policies.Add(new AuditPolicy());
        options.PublishMessage<RecordAuditEntry>().ToLocalQueue(Queue).UseDurableInbox();
        return options;
    }
}
