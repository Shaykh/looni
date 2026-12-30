using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Une affiliation enregistrée a changé.</summary>
/// <param name="Change"><c>granted</c>, <c>updated</c>, <c>revoked</c> ou <c>expired</c>.</param>
/// <param name="Source"><c>email_domain</c>, <c>manual</c> ou <c>federation</c>.</param>
[IntegrationEvent("access.affiliation-changed.v1", DataClassification.Internal)]
public sealed record AffiliationChangedV1(Guid UserId, Guid InstitutionId, string Change, string Source);
