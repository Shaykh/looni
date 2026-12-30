namespace Pnmt.Access.Application.Identity;

/// <summary>Demande la recopie d'un compte vers le fournisseur d'identité (D3), avec la transaction en cours.</summary>
public interface IIdentitySync
{
    Task RequestAsync(Guid userId);
}
