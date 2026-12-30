namespace Pnmt.IntegrationTests.Organization;

/// <summary>Utilisateur d'un test : identifiant du profil et client authentifié.</summary>
public sealed record Actor(Guid UserId, HttpClient Client);
