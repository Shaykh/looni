using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

/// <param name="ExternalId"><c>sub</c> du titulaire.</param>
public sealed record UpdatedAffiliation(string ExternalId, AffiliationDto Affiliation);
