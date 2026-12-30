using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

/// <param name="ExternalId"><c>sub</c> du demandeur.</param>
public sealed record RequestedAffiliation(string ExternalId, Guid RequestId);
