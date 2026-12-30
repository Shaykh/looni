using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Préavis : l'affiliation arrive à échéance (RG-038). Émis une fois par affiliation et par date de fin.</summary>
/// <param name="EndDate">Dernier jour de validité.</param>
[IntegrationEvent("access.affiliation-expiring.v1", DataClassification.Internal)]
public sealed record AffiliationExpiringV1(Guid AffiliationId, Guid UserId, Guid InstitutionId, DateOnly EndDate);
