using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Security;
using Shouldly;

namespace Pnmt.Access.UnitTests;

public sealed class SubjectSnapshotTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 15, 23, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 3, 15);
    private static readonly Guid User = Guid.CreateVersion7();

    [Fact]
    public void Without_profile_there_is_no_subject() => SubjectSnapshot.Unknown.Evaluate(Now).ShouldBeNull();

    [Fact]
    public void Active_account_keeps_its_assignments_and_affiliations()
    {
        var subject = Snapshot().Evaluate(Now)!;

        subject.UserId.ShouldBe(User);
        subject.Assignments.ShouldHaveSingleItem().Role.ShouldBe(Role.Reader);
        subject.Affiliations.ShouldHaveSingleItem().Status.ShouldBe("student");
    }

    [Fact]
    public void Suspended_or_disabled_account_has_no_right()
    {
        var subject = (Snapshot() with { Active = false }).Evaluate(Now)!;

        subject.UserId.ShouldBe(User);
        subject.Assignments.ShouldBeEmpty();
        subject.Affiliations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Account_has_no_right_from_its_end_date(int daysFromToday, int expected)
    {
        var subject = (Snapshot() with { AccountEndDate = Today.AddDays(daysFromToday) }).Evaluate(Now)!;

        subject.Assignments.Count.ShouldBe(expected);
        subject.Affiliations.Count.ShouldBe(expected);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public void Assignment_is_valid_through_its_end_date(int daysFromToday, int expected)
    {
        var snapshot = Snapshot() with
        {
            Assignments = [new SnapshotAssignment(Role.Reader, ScopeUnitId: null, Today.AddDays(daysFromToday))],
        };

        snapshot.Evaluate(Now)!.Assignments.Count.ShouldBe(expected);
    }

    [Theory]
    [InlineData(-10, -1, 0)]
    [InlineData(-10, 0, 1)]
    [InlineData(1, 30, 0)]
    public void Affiliation_counts_between_its_start_and_end_dates(int start, int end, int expected)
    {
        var snapshot = Snapshot() with
        {
            Affiliations = [new SnapshotAffiliation(Guid.CreateVersion7(), "staff", "manual", Today.AddDays(start), Today.AddDays(end))],
        };

        snapshot.Evaluate(Now)!.Affiliations.Count.ShouldBe(expected);
    }

    [Fact]
    public void Same_cached_value_loses_its_rights_when_the_day_changes()
    {
        var snapshot = Snapshot() with { Assignments = [new SnapshotAssignment(Role.Reader, null, Today)] };

        snapshot.Evaluate(Now)!.Assignments.ShouldHaveSingleItem();
        snapshot.Evaluate(Now.AddHours(1))!.Assignments.ShouldBeEmpty();
    }

    [Fact]
    public void Management_roles_give_one_implicit_affiliation_per_institution()
    {
        var institution = Guid.CreateVersion7();
        var snapshot = Snapshot() with
        {
            Assignments =
            [
                new SnapshotAssignment(Role.Validator, Guid.CreateVersion7(), Today, institution),
                new SnapshotAssignment(Role.LibraryManager, Guid.CreateVersion7(), Today.AddDays(9), institution),
                new SnapshotAssignment(Role.Depositor, Guid.CreateVersion7(), EndDate: null, Guid.CreateVersion7()),
                new SnapshotAssignment(Role.InstitutionAdmin, Guid.CreateVersion7(), Today.AddDays(-1), Guid.CreateVersion7()),
            ],
            Affiliations = [],
        };

        var affiliation = snapshot.Evaluate(Now)!.Affiliations.ShouldHaveSingleItem();

        affiliation.ShouldBe(new SubjectAffiliation(institution, "staff", "role", Today.AddDays(9)));
    }

    private static SubjectSnapshot Snapshot() => new(
        User,
        Active: true,
        AccountEndDate: null,
        [new SnapshotAssignment(Role.Reader, ScopeUnitId: null, EndDate: null)],
        [new SnapshotAffiliation(Guid.CreateVersion7(), "student", "email_domain", Today.AddDays(-30), Today.AddDays(30))]);
}
