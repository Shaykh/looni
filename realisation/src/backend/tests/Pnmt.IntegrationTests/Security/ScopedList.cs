namespace Pnmt.IntegrationTests.Security;

public sealed record ScopedList(IReadOnlyList<Guid> Ids, string Sql);
