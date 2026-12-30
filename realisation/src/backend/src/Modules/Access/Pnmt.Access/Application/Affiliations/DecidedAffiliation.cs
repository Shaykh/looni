using FluentValidation;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

/// <param name="ExternalId"><c>sub</c> du demandeur, dont les droits changent.</param>
public sealed record DecidedAffiliation(string ExternalId, Guid RequestId);
