using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Une demande d'affiliation a été approuvée ou refusée ; le motif n'est pas transporté.</summary>
/// <param name="Decision"><c>approved</c> ou <c>rejected</c>.</param>
[IntegrationEvent("access.affiliation-request-decided.v1", DataClassification.Internal)]
public sealed record AffiliationRequestDecidedV1(Guid RequestId, Guid UserId, Guid InstitutionId, string Decision);
