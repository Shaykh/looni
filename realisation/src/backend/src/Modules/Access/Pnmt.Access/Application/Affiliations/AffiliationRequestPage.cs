using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Affiliations;

public sealed record AffiliationRequestPage(int Page, int PageSize, int TotalItems, IReadOnlyList<AffiliationRequestDto> Items);
