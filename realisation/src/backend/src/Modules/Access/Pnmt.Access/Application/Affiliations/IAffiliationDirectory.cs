namespace Pnmt.Access.Application.Affiliations;

/// <summary>
/// Lecture des demandes d'affiliation. Le numéro d'étudiant n'est rendu qu'à l'<c>institution-admin</c> de
/// l'établissement demandé (RG-039), et seulement sur les lectures de gestion.
/// </summary>
public interface IAffiliationDirectory
{
    /// <summary>Demandes de la portée de l'acteur, les plus anciennes d'abord.</summary>
    Task<AffiliationRequestPage> ListAsync(string status, int page, int pageSize, CancellationToken ct);

    /// <summary>Demande vue par la gestion, sans contrôle de portée : l'appelant l'a fait.</summary>
    Task<AffiliationRequestDto?> FindManagedAsync(Guid requestId, CancellationToken ct);

    /// <summary>Demandes d'un compte telles que leur auteur les voit : jamais le numéro d'étudiant.</summary>
    Task<IReadOnlyList<AffiliationRequestDto>> ForRequesterAsync(Guid userId, Guid? requestId, CancellationToken ct);
}
