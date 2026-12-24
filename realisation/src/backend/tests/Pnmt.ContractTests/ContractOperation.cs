namespace Pnmt.ContractTests;

internal sealed record ContractOperation(string OperationId, string Method, string Route, string Policy, bool IsAnonymous);
