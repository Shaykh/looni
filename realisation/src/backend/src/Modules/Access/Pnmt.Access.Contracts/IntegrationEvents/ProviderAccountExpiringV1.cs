using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Préavis : le compte d'un prestataire prend fin (RG-023). Émis une fois par compte et par date de fin.</summary>
/// <param name="EndDate">Premier jour où le compte n'ouvre plus de droits.</param>
[IntegrationEvent("access.provider-account-expiring.v1", DataClassification.Internal)]
public sealed record ProviderAccountExpiringV1(Guid UserId, DateOnly EndDate);
