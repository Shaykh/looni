using Pnmt.Infrastructure.Common.Identity;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

/// <summary>Commande qui crée un compte chez le fournisseur d'identité.</summary>
public interface IProvisioningCommand
{
    IdentityProvisioning Provisioning { get; }
}
