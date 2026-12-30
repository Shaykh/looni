namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Rôles techniques (PNMT-CI-Securite.md §2) : rôles Keycloak du client <c>pnmt-api</c>.</summary>
public static class Role
{
    public const string NationalAdmin = "national-admin";
    public const string InstitutionAdmin = "institution-admin";
    public const string LibraryManager = "library-manager";
    public const string Validator = "validator";
    public const string DigitizationProvider = "digitization-provider";
    public const string Supervisor = "supervisor";
    public const string Depositor = "depositor";
    public const string Reader = "reader";

    /// <summary>Rôle sensible : inutilisable sans second facteur (Sécurité §2, RG-019).</summary>
    public static bool RequiresSecondFactor(string role) =>
        role is NationalAdmin or InstitutionAdmin or LibraryManager or Validator or DigitizationProvider;
}
