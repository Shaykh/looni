using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Une demande d'affiliation a été déposée.</summary>
[IntegrationEvent("access.affiliation-requested.v1", DataClassification.Internal)]
public sealed record AffiliationRequestedV1(Guid RequestId, Guid UserId, Guid InstitutionId, string AffiliationStatus);
