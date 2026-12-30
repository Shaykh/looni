namespace Pnmt.Access.Application.Affiliations;

/// <summary>Chiffrement applicatif du numéro d'étudiant (D8), lié à sa demande.</summary>
public interface IStudentNumberProtector
{
    byte[] Protect(Guid requestId, string studentNumber);

    /// <returns><c>null</c> si la valeur ne peut pas être déchiffrée (clé retirée, valeur altérée).</returns>
    string? Unprotect(Guid requestId, byte[] protectedValue);
}
