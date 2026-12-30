namespace Pnmt.IntegrationTests.Platform;

public sealed class LedgerEntry
{
    public Guid Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string OwnerLabel { get; set; } = string.Empty;
}
