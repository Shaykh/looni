namespace Pnmt.IntegrationTests.Fixtures.Contract;

/// <summary>Réponse non conforme au contrat.</summary>
public sealed class ContractViolationException(string message) : Exception(message);
