using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.Organization.UnitTests;

public sealed class OrganizationUnitTests
{
    [Fact]
    public void Institution_is_its_own_root_and_active()
    {
        var institution = Samples.Institution();

        institution.IsRoot.ShouldBeTrue();
        institution.InstitutionId.ShouldBe(institution.Id);
        institution.Active.ShouldBeTrue();
        institution.ValidFrom.ShouldBe(new DateOnly(2027, 1, 15));
        institution.History.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(UnitType.Faculty, "Nom", "SIG", "type")]
    [InlineData(UnitType.University, "  ", "SIG", "name")]
    [InlineData(UnitType.University, "Nom", "", "acronym")]
    public void Invalid_institution_is_refused(UnitType type, string name, string acronym, string field)
    {
        var result = OrganizationUnit.CreateInstitution(new NewInstitution(type, name, acronym, Sector.Private), Samples.Now);

        result.Error.Code.ShouldBe("validation.failed");
        result.Error.Details!.Keys.ShouldBe([field]);
    }

    [Fact]
    public void Too_long_values_are_refused()
    {
        var result = OrganizationUnit.CreateInstitution(
            new NewInstitution(UnitType.School, new string('n', 301), new string('s', 31), Sector.Public, new string('c', 101)),
            Samples.Now);

        result.Error.Details!.Keys.ShouldBe(["name", "acronym", "city"], ignoreOrder: true);
    }

    [Fact]
    public void Child_inherits_the_institution_of_its_parent()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);
        var department = Samples.Child(ufr, UnitType.Department, "Département");

        department.ParentId.ShouldBe(ufr.Id);
        department.InstitutionId.ShouldBe(institution.Id);
    }

    [Fact]
    public void Child_cannot_be_created_under_an_inactive_parent()
    {
        var institution = Samples.Institution();
        var parent = institution.AsParent() with { Active = false };

        var result = OrganizationUnit.CreateChild(parent, new NewUnit(UnitType.Ufr, "UFR"), Samples.Now);

        result.Error.Code.ShouldBe("validation.failed");
        result.Error.Details!.Keys.ShouldBe(["parentId"]);
    }

    [Fact]
    public void Rename_is_recorded_with_before_after_author_date_and_reason()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var result = ufr.Update(
            new UnitUpdate { Name = "UFR des sciences", Reason = "Réforme" }, Samples.Facts(institution), Samples.Author, Samples.Later);

        result.Value.Changes.ShouldBe(["name"]);
        result.Value.IsMove.ShouldBeFalse();
        var entry = ufr.History.ShouldHaveSingleItem();
        entry.Change.Before.Name.ShouldBe("UFR d'essai");
        entry.Change.After.Name.ShouldBe("UFR des sciences");
        entry.ChangedBy.ShouldBe(Samples.Author);
        entry.ChangedAt.ShouldBe(Samples.Later);
        entry.Reason.ShouldBe("Réforme");
        ufr.UpdatedAt.ShouldBe(Samples.Later);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Rename_move_and_deactivation_require_a_reason(string? reason)
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);
        var other = Samples.Child(institution, UnitType.Faculty, "Faculté");
        var lab = Samples.Child(ufr, UnitType.Laboratory, "Laboratoire");

        UnitUpdate[] updates =
        [
            new() { Name = "Autre nom", Reason = reason },
            new() { ParentId = other.Id, Reason = reason },
            new() { Active = false, Reason = reason },
        ];

        foreach (var update in updates)
        {
            var result = lab.Update(update, Samples.Facts(update.ParentId is null ? ufr : other), Samples.Author, Samples.Later);

            result.Error.Details!.Keys.ShouldBe(["changeReason"]);
        }

        lab.Name.ShouldBe("Laboratoire");
        lab.ParentId.ShouldBe(ufr.Id);
        lab.Active.ShouldBeTrue();
        lab.History.ShouldBeEmpty();
    }

    [Fact]
    public void Move_changes_parent_and_institution()
    {
        var source = Samples.Institution();
        var target = Samples.Institution(UnitType.School);
        var lab = Samples.Child(source, UnitType.Laboratory, "Laboratoire");

        var result = lab.Update(
            new UnitUpdate { ParentId = target.Id, Reason = "Transfert" }, Samples.Facts(target), Samples.Author, Samples.Later);

        result.Value.Changes.ShouldBe(["parent"]);
        result.Value.PreviousParentId.ShouldBe(source.Id);
        result.Value.NewParentId.ShouldBe(target.Id);
        lab.InstitutionId.ShouldBe(target.Id);
    }

    [Fact]
    public void Institution_cannot_be_moved()
    {
        var institution = Samples.Institution();
        var other = Samples.Institution();

        var result = institution.Update(
            new UnitUpdate { ParentId = other.Id, Reason = "Essai" }, Samples.Facts(other), Samples.Author, Samples.Later);

        result.Error.Code.ShouldBe("organization.invalid-move");
    }

    [Fact]
    public void Unit_cannot_be_moved_under_itself_or_a_descendant()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);
        var department = Samples.Child(ufr, UnitType.Department, "Département");

        var result = ufr.Update(
            new UnitUpdate { ParentId = department.Id, Reason = "Essai" },
            Samples.Facts(department, isDescendant: true), Samples.Author, Samples.Later);

        result.Error.Code.ShouldBe("organization.invalid-move");
        ufr.ParentId.ShouldBe(institution.Id);
    }

    [Fact]
    public void Move_revalidates_the_type_the_existence_and_the_activity_of_the_new_parent()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);
        var lab = Samples.Child(ufr, UnitType.Laboratory, "Laboratoire");
        var department = Samples.Child(ufr, UnitType.Department, "Département");

        Error Move(Guid parentId, UnitParent? parent) => department.Update(
            new UnitUpdate { ParentId = parentId, Reason = "Essai" },
            new UnitTreeFacts(parent, TargetIsSelfOrDescendant: false, HasActiveChildren: false),
            Samples.Author,
            Samples.Later).Error;

        Move(lab.Id, lab.AsParent()).Code.ShouldBe("organization.invalid-parent-type");
        Move(Guid.CreateVersion7(), parent: null).Code.ShouldBe("organization.not-found");
        var faculty = Samples.Child(institution, UnitType.Faculty, "Faculté").AsParent() with { Active = false };
        Move(faculty.Id, faculty).Details!.Keys.ShouldBe(["parentId"]);
        department.ParentId.ShouldBe(ufr.Id);
    }

    [Fact]
    public void Deactivation_is_refused_while_a_child_is_active()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var result = ufr.Update(
            new UnitUpdate { Active = false, Reason = "Fermeture" },
            Samples.Facts(institution, hasActiveChildren: true), Samples.Author, Samples.Later);

        result.Error.Code.ShouldBe("organization.has-active-children");
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        ufr.Active.ShouldBeTrue();
    }

    [Fact]
    public void Deactivation_then_reactivation_sets_and_clears_the_end_date()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var closed = ufr.Update(
            new UnitUpdate { Active = false, Reason = "Fermeture" }, Samples.Facts(institution), Samples.Author, Samples.Later);

        closed.Value.Changes.ShouldBe(["active"]);
        ufr.ValidTo.ShouldBe(new DateOnly(2027, 1, 18));

        var reopened = ufr.Update(
            new UnitUpdate { Active = true, Reason = "Réouverture" }, Samples.Facts(institution), Samples.Author, Samples.Later);

        reopened.Value.Changes.ShouldBe(["active"]);
        ufr.ValidTo.ShouldBeNull();
        ufr.History.Count.ShouldBe(2);
    }

    [Fact]
    public void Deactivation_before_a_future_start_ends_on_the_start_date()
    {
        var institution = Samples.Institution();
        var start = new DateOnly(2027, 1, 24);
        var ufr = OrganizationUnit.CreateChild(
            institution.AsParent(), new NewUnit(UnitType.Ufr, "UFR à venir", ValidFrom: start), Samples.Now).Value;

        var closed = ufr.Update(
            new UnitUpdate { Active = false, Reason = "Annulation" }, Samples.Facts(institution), Samples.Author, Samples.Later);

        closed.IsSuccess.ShouldBeTrue();
        ufr.ValidTo.ShouldBe(start);
    }

    [Fact]
    public void Reactivation_requires_an_active_parent()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);
        ufr.Update(new UnitUpdate { Active = false, Reason = "Fermeture" }, Samples.Facts(institution), Samples.Author, Samples.Now);

        var result = ufr.Update(
            new UnitUpdate { Active = true, Reason = "Réouverture" },
            new UnitTreeFacts(institution.AsParent() with { Active = false }, TargetIsSelfOrDescendant: false, HasActiveChildren: false),
            Samples.Author,
            Samples.Later);

        result.Error.Details!.Keys.ShouldBe(["active"]);
        ufr.Active.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, "2027-02-01")] // sans désactivation
    [InlineData(false, "2027-01-01")] // avant la date de début
    public void Incoherent_end_date_is_refused(bool active, string validTo)
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var result = ufr.Update(
            new UnitUpdate
            {
                Active = active,
                ValidTo = DateOnly.Parse(validTo, System.Globalization.CultureInfo.InvariantCulture),
                Reason = "Essai",
            },
            Samples.Facts(institution), Samples.Author, Samples.Later);

        result.Error.Details!.Keys.ShouldBe(["validTo"]);
    }

    [Fact]
    public void Contact_details_need_no_reason_and_leave_no_history()
    {
        var institution = Samples.Institution();

        var result = institution.Update(
            new UnitUpdate { City = "Bouaké" }, Samples.Facts(parent: null), Samples.Author, Samples.Later);

        result.Value.Changes.ShouldBeEmpty();
        institution.City.ShouldBe("Bouaké");
        institution.History.ShouldBeEmpty();
        institution.UpdatedAt.ShouldBe(Samples.Later);
    }

    [Fact]
    public void Contact_details_are_reserved_to_institutions()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var result = ufr.Update(
            new UnitUpdate { City = "Bouaké", Website = "https://ufr.test.invalid" },
            Samples.Facts(institution), Samples.Author, Samples.Later);

        result.Error.Details!.Keys.ShouldBe(["city", "website"], ignoreOrder: true);
    }

    [Fact]
    public void Unchanged_values_record_nothing()
    {
        var institution = Samples.Institution();
        var ufr = Samples.Child(institution);

        var result = ufr.Update(
            new UnitUpdate { Name = ufr.Name, ParentId = institution.Id, Active = true },
            Samples.Facts(institution), Samples.Author, Samples.Later);

        result.Value.Changes.ShouldBeEmpty();
        ufr.History.ShouldBeEmpty();
        ufr.UpdatedAt.ShouldBe(Samples.Now);
    }
}
