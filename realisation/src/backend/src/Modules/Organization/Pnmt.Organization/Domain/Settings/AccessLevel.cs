namespace Pnmt.Organization.Domain.Settings;

/// <summary>Niveaux de diffusion, du moins au plus restrictif (Sécurité §4) : l'ordre des valeurs est significatif.</summary>
public enum AccessLevel
{
    Public,
    Authenticated,
    Institution,
    Guests,
    None,
}
