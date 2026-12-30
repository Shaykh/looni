namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Ce que seul le handler d'une commande <see cref="AuditedAttribute"/> connaît. Paramètre du handler ; l'acteur,
/// les rôles, l'adresse, l'agent et la corrélation sont ajoutés par <see cref="AuditMiddleware"/>.
/// </summary>
/// <remarks>
/// <see cref="SetBefore"/> et <see cref="SetAfter"/> figent l'état à l'instant de l'appel : appeler le premier
/// avant de modifier l'agrégat. L'état est un objet (jamais une valeur isolée) ; les propriétés qui portent un mot
/// de passe, un jeton, un secret ou un numéro d'étudiant sont masquées. Seuls la ressource et la portée sont
/// conservées pour une commande refusée ou en échec.
/// </remarks>
public interface IAuditContext
{
    void SetResource(string resourceType, Guid resourceId);

    void SetScope(Guid? unitId);

    void SetBefore(object state);

    void SetAfter(object state);
}
