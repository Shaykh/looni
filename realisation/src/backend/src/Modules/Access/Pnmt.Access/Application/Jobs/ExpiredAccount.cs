namespace Pnmt.Access.Application.Jobs;

/// <summary>Compte traité ; <c>null</c> si rien n'était à faire.</summary>
/// <param name="ExternalId">Sujet dont le cache est à invalider.</param>
public sealed record ExpiredAccount(string? ExternalId);
