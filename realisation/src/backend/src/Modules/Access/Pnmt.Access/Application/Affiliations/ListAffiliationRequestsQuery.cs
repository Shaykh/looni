using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public sealed record ListAffiliationRequestsQuery(string? Status, int? Page, int? PageSize);
