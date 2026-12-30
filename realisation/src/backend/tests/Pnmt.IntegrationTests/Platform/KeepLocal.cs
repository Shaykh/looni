namespace Pnmt.IntegrationTests.Platform;

/// <summary>Message interne, tel le futur <c>RecordAuditEntry</c> : il ne doit pas sortir du processus.</summary>
public sealed record KeepLocal(Guid Id);
