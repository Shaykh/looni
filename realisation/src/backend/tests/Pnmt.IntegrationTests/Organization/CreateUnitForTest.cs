using Pnmt.Organization.Domain.Units;

namespace Pnmt.IntegrationTests.Organization;

public sealed record CreateUnitForTest(Guid ParentId, UnitType Type, string Name);
