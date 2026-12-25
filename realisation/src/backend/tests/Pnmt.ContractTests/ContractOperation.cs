namespace Pnmt.ContractTests;

/// <param name="Responses">Codes de réponse comparés (401 et 500 exclus), triés et séparés par des virgules.</param>
internal sealed record ContractOperation(
    string OperationId, string Method, string Route, string Policy, bool IsAnonymous, string Responses = "");
