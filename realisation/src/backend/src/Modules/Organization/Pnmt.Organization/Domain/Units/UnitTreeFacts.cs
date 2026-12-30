namespace Pnmt.Organization.Domain.Units;

/// <summary>Faits sur l'arbre, lus sous son verrou, nécessaires aux règles d'une modification.</summary>
/// <param name="TargetParent">
/// Nouveau parent en cas de déplacement, sinon parent actuel ; absent pour un établissement ou si le parent
/// demandé n'existe pas.
/// </param>
/// <param name="TargetIsSelfOrDescendant">Le nouveau parent est l'unité ou l'un de ses descendants.</param>
/// <param name="HasActiveChildren">Au moins un enfant direct actif.</param>
public sealed record UnitTreeFacts(UnitParent? TargetParent, bool TargetIsSelfOrDescendant, bool HasActiveChildren);
