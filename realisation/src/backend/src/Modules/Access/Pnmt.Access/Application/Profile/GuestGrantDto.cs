using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Users;

namespace Pnmt.Access.Application.Profile;

/// <summary>Invitation reçue ; aucune avant l'itération 03.</summary>
public sealed record GuestGrantDto(string PnmtId, string Title, DateOnly EndDate, bool CanDownload);
