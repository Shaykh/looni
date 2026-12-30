using Pnmt.Organization.Domain.Disciplines;
using Shouldly;

namespace Pnmt.Organization.UnitTests;

public sealed class DisciplineTests
{
    [Fact]
    public void Domain_and_child_discipline_are_created()
    {
        var domain = Root("SCI");

        var child = Discipline.Create(
            " INFO ", "Informatique", domain.Id, new DisciplineParent(domain.Id, []), active: true, Samples.Now).Value;

        child.ParentId.ShouldBe(domain.Id);
        child.Code.ShouldBe("INFO");
        child.Active.ShouldBeTrue();
    }

    [Fact]
    public void Unknown_parent_is_refused()
    {
        var result = Discipline.Create("INFO", "Informatique", Guid.CreateVersion7(), parent: null, active: true, Samples.Now);

        result.Error.Code.ShouldBe("validation.failed");
        result.Error.Details!.Keys.ShouldBe(["parentId"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cycle_is_refused(bool underItself)
    {
        var domain = Root("SCI");
        var parent = underItself
            ? new DisciplineParent(domain.Id, [])
            : new DisciplineParent(Guid.CreateVersion7(), [domain.Id]);

        var result = domain.Update("SCI", "Sciences", parent.Id, parent, active: true, Samples.Later);

        result.Error.Details!.Keys.ShouldBe(["parentId"]);
        domain.ParentId.ShouldBeNull();
    }

    [Fact]
    public void Discipline_is_deactivated_never_deleted()
    {
        var domain = Root("SCI");

        domain.Update("SCI", "Sciences", parentId: null, parent: null, active: false, Samples.Later).IsSuccess.ShouldBeTrue();

        domain.Active.ShouldBeFalse();
        domain.UpdatedAt.ShouldBe(Samples.Later);
    }

    [Fact]
    public void Missing_or_too_long_values_are_refused()
    {
        var result = Discipline.Create(new string('c', 31), " ", parentId: null, parent: null, active: true, Samples.Now);

        result.Error.Details!.Keys.ShouldBe(["code", "label"], ignoreOrder: true);
    }

    private static Discipline Root(string code) =>
        Discipline.Create(code, "Sciences", parentId: null, parent: null, active: true, Samples.Now).Value;
}
