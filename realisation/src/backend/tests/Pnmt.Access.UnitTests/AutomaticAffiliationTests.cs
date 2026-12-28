using NSubstitute;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Organization.Contracts;
using Shouldly;
using Wolverine;

namespace Pnmt.Access.UnitTests;

/// <summary>Échéance de l'affiliation automatique (H1) : 31 octobre suivant la fin de l'année académique.</summary>
public sealed class AutomaticAffiliationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("2026-12-15T12:00:00+00:00", "2027-10-31")]
    [InlineData("2027-08-31T23:59:59+00:00", "2027-10-31")]
    [InlineData("2027-09-01T00:00:00+00:00", "2028-10-31")]
    [InlineData("2027-10-31T12:00:00+00:00", "2028-10-31")]
    // Encore le 31 août à Abidjan.
    [InlineData("2027-09-01T00:30:00+01:00", "2027-10-31")]
    public async Task US008_End_date_follows_the_academic_year_in_Abidjan_time(string now, string expected)
    {
        var user = UserProfile.Create(
            "sub", "compte@demo.example", "Compte Fictif", DateTimeOffset.UnixEpoch);
        var institution = Guid.CreateVersion7();
        var store = Substitute.For<IAffiliationStore>();
        store.ClaimAuthenticationAsync(user.Id, Arg.Any<DateTimeOffset>(), Ct).Returns(true);
        store.FindUserAsync(user.Id, Ct).Returns(user);
        store.ForInstitutionAsync(user.Id, institution, Ct).Returns([]);
        var organization = Substitute.For<IOrganizationModule>();
        organization.FindInstitutionByEmailDomainAsync("demo.example", Ct).Returns(institution);
        var clock = new FixedClock(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));
        var audit = new RecordAuditEntry
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = clock.GetUtcNow(),
            Action = "access.automatic-affiliation",
            CorrelationId = "test",
        };

        var result = await ApplyAutomaticAffiliationHandler.Handle(
            new ApplyAutomaticAffiliationCommand(user.Id, "compte@demo.example", clock.GetUtcNow(), audit),
            store,
            organization,
            Substitute.For<IIntegrationEventPublisher>(),
            Substitute.For<IMessageBus>(),
            clock,
            Ct);

        result.IsSuccess.ShouldBeTrue();
        store.Received(1).Add(Arg.Is<Affiliation>(a =>
            a.EndDate == DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
