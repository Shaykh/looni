using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>Demande relue après une décision.</summary>
public sealed record GetAffiliationRequestQuery(Guid RequestId);
