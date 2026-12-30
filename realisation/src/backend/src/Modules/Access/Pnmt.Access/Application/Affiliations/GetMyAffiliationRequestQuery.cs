using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>Demande relue par son auteur après son dépôt.</summary>
public sealed record GetMyAffiliationRequestQuery(Guid RequestId);
