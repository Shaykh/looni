using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

/// <summary>Profil d'un compte vu par son titulaire : aucune donnée d'un autre compte.</summary>
public interface IMyProfileReader
{
    Task<MyProfileDto?> FindAsync(Guid userId, CancellationToken ct);
}
