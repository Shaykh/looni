using System.Text.Json.Serialization;

namespace Pnmt.Access.Application.Users;

public sealed record UserPage(int Page, int PageSize, int TotalItems, IReadOnlyList<UserDto> Items);
