namespace Pnmt.IntegrationTests.Access;

/// <summary>Établissement, avec une UFR et un département dessous.</summary>
public sealed record Institution(Guid Id, Guid Ufr, Guid Department);
