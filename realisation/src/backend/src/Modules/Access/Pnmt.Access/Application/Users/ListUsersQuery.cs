using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public sealed record ListUsersQuery(UserFilter Filter, int? Page, int? PageSize);
