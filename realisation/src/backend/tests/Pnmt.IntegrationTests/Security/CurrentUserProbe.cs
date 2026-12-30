namespace Pnmt.IntegrationTests.Security;

public sealed record CurrentUserProbe(Guid? UserId, IReadOnlyList<string> UsableRoles, IReadOnlyList<Guid> Affiliations);
