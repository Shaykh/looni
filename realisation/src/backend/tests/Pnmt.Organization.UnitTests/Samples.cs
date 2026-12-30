using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.UnitTests;

/// <summary>Données fictives.</summary>
internal static class Samples
{
    public static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Later = Now.AddDays(3);
    public static readonly Guid Author = Guid.CreateVersion7();

    public static OrganizationUnit Institution(UnitType type = UnitType.University) =>
        OrganizationUnit.CreateInstitution(new NewInstitution(type, "Université d'essai", "UE", Sector.Public), Now).Value;

    public static OrganizationUnit Child(OrganizationUnit parent, UnitType type = UnitType.Ufr, string name = "UFR d'essai") =>
        OrganizationUnit.CreateChild(parent.AsParent(), new NewUnit(type, name), Now).Value;

    public static UnitTreeFacts Facts(OrganizationUnit? parent, bool isDescendant = false, bool hasActiveChildren = false) =>
        new(parent?.AsParent(), isDescendant, hasActiveChildren);
}
