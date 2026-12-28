namespace Pnmt.Access.Application.Identity;

/// <summary>
/// Message local durable : recopie l'état courant d'un compte vers le fournisseur d'identité. Il ne porte aucun
/// delta : un message rejoué, en retard ou dans le désordre donne le même résultat.
/// </summary>
/// <param name="UserId">Profil.</param>
public sealed record SyncIdentityAccount(Guid UserId);
