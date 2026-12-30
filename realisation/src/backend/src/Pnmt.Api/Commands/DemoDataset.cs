// Les formes du jeu et ses valeurs se lisent ensemble.
#pragma warning disable MA0048
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Api.Commands;

/// <summary>Établissement fictif et ses unités.</summary>
public sealed record DemoInstitution(
    string Key,
    string Name,
    string Acronym,
    string Type,
    string Sector,
    IReadOnlyList<string> EmailDomains,
    IReadOnlyList<DemoUnit> Units);

/// <param name="Key">Repère de portée des comptes.</param>
/// <param name="ParentKey">Unité parente ; l'établissement si absent.</param>
public sealed record DemoUnit(string Key, string? ParentKey, string Type, string Name, string Acronym);

/// <summary>Discipline d'exemple ; ce n'est pas la nomenclature CAMES.</summary>
public sealed record DemoDiscipline(string Code, string Label, string? ParentCode = null);

/// <param name="Key">Nom du compte dans les journaux, à la place du courriel.</param>
/// <param name="ScopeKey">Établissement ou unité de la portée ; aucune si absent.</param>
public sealed record DemoAccount(string Key, string Email, string DisplayName, string Role, string? ScopeKey = null);

/// <summary>Jeu de démonstration : tout y est fictif, adresses en <c>.example</c>.</summary>
public static class DemoDataset
{
    public const string ProviderCompany = "Numérisation Démo (société fictive)";

    public static IReadOnlyList<DemoInstitution> Institutions { get; } =
    [
        new("a", "Université fictive des Lagunes", "UFL-DEMO", "university", "public", ["etu.ufl.example"],
        [
            new("a-ufr", null, "ufr", "UFR Sciences (démonstration)", "UFR-SCI"),
            new("a-dept", "a-ufr", "department", "Département d'informatique (démonstration)", "DEP-INFO"),
            new("a-ufr2", null, "ufr", "UFR Lettres (démonstration)", "UFR-LET"),
        ]),
        new("b", "Institut fictif de la Savane", "IFS-DEMO", "institute", "private", [],
        [
            new("b-ufr", null, "ufr", "UFR Gestion (démonstration)", "UFR-GES"),
            new("b-dept", "b-ufr", "department", "Département de management (démonstration)", "DEP-MGT"),
        ]),
    ];

    /// <summary>Parents avant enfants.</summary>
    public static IReadOnlyList<DemoDiscipline> Disciplines { get; } =
    [
        new("DEMO-SCI", "Exemple fictif - Sciences"),
        new("DEMO-INF", "Exemple fictif - Informatique", "DEMO-SCI"),
        new("DEMO-LET", "Exemple fictif - Lettres"),
        new("DEMO-GES", "Exemple fictif - Gestion"),
    ];

    public static IReadOnlyList<DemoAccount> Accounts { get; } =
    [
        new("national-admin-1", "admin.national1@pnmt.example", "Admin National-Un", Role.NationalAdmin),
        new("national-admin-2", "admin.national2@pnmt.example", "Admin National-Deux", Role.NationalAdmin),
        .. InstitutionAccounts("a"),
        .. InstitutionAccounts("b"),
        new("student", "etudiant@etu.ufl.example", "Compte Etudiant-Fictif", Role.Depositor),
        new("researcher", "chercheur@chercheurs.example", "Compte Chercheur-Fictif", Role.Depositor),
    ];

    private static DemoAccount[] InstitutionAccounts(string key) =>
    [
        Account("institution-admin", "admin", "Administrateur", Role.InstitutionAdmin, key),
        Account("library-manager", "bibliotheque", "Bibliothecaire", Role.LibraryManager, key),
        Account("validator", "validateur", "Validateur", Role.Validator, key + "-ufr"),
        Account("digitization-provider", "numerisation", "Prestataire", Role.DigitizationProvider, key),
        Account("supervisor", "encadrant", "Encadrant", Role.Supervisor, key),
        Account("depositor", "deposant", "Deposant", Role.Depositor, key),
    ];

    private static DemoAccount Account(string keyPrefix, string mailbox, string name, string role, string scopeKey)
    {
        var letter = scopeKey[0];
        return new(
            $"{keyPrefix}-{letter}",
            $"{mailbox}.{letter}@pnmt.example",
            $"{name} Fictif-{char.ToUpperInvariant(letter)}",
            role,
            scopeKey);
    }
}
