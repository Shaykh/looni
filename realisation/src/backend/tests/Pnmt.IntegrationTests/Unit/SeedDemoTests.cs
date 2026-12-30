using Microsoft.Extensions.Configuration;
using Pnmt.Api.Commands;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

/// <summary><c>--seed-demo</c> sans dépendance : configuration, refus et contenu du jeu.</summary>
public sealed class SeedDemoTests
{
    private const string Password = "Mot-de-passe-de-test";

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("yes")]
    public void Seed_is_refused_unless_enabled(string? enabled)
    {
        var (settings, refusal) = Read(enabled, Password, Password);

        settings.ShouldBeNull();
        refusal.ShouldNotBeNull().ShouldContain(SeedSettings.EnabledKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("onze-signes")]
    [InlineData("             ")]
    public void Missing_or_short_password_is_refused_by_name_only(string? password)
    {
        var (settings, refusal) = Read("true", password, Password);
        var (other, otherRefusal) = Read("true", Password, password);

        settings.ShouldBeNull();
        refusal.ShouldNotBeNull().ShouldContain(SeedSettings.NationalAdminPasswordKey);
        other.ShouldBeNull();
        otherRefusal.ShouldNotBeNull().ShouldContain(SeedSettings.AccountPasswordKey);
        if (!string.IsNullOrWhiteSpace(password))
        {
            refusal.ShouldNotContain(password);
            otherRefusal.ShouldNotContain(password);
        }
    }

    [Fact]
    public void Complete_configuration_is_accepted()
    {
        var (settings, refusal) = Read("True", "douze-signes", Password);

        refusal.ShouldBeNull();
        settings.ShouldNotBeNull().NationalAdminPassword.ShouldBe("douze-signes");
        settings.AccountPassword.ShouldBe(Password);
    }

    [Fact]
    public void Dataset_covers_every_role_per_institution_with_example_addresses()
    {
        var accounts = DemoDataset.Accounts;

        accounts.ShouldAllBe(account => account.Email.EndsWith(".example", StringComparison.Ordinal));
        accounts.Select(account => account.Email).ShouldBeUnique(StringComparer.Ordinal);
        accounts.Select(account => account.Key).ShouldBeUnique(StringComparer.Ordinal);
        accounts.Count(account => string.Equals(account.Role, Role.NationalAdmin, StringComparison.Ordinal)).ShouldBe(2);
        foreach (var institution in DemoDataset.Institutions)
        {
            accounts.Where(account => account.ScopeKey?.StartsWith(institution.Key, StringComparison.Ordinal) == true)
                .Select(account => account.Role)
                .ShouldBe(
                    [
                        Role.InstitutionAdmin, Role.LibraryManager, Role.Validator, Role.DigitizationProvider,
                        Role.Supervisor, Role.Depositor,
                    ],
                    ignoreOrder: true);
            institution.Units.Select(unit => unit.Type).ShouldContain("ufr", StringComparer.Ordinal);
            institution.Units.Select(unit => unit.Type).ShouldContain("department", StringComparer.Ordinal);
        }

        var domain = DemoDataset.Institutions[0].EmailDomains.ShouldHaveSingleItem();
        accounts.Where(account => account.Email.EndsWith("@" + domain, StringComparison.Ordinal))
            .ShouldHaveSingleItem().Key.ShouldBe("student");
    }

    [Fact]
    public async Task Disabled_seed_stops_before_reaching_any_dependency()
    {
        // Hôtes injoignables : le refus précède toute connexion, donc toute écriture.
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:Pnmt"] = "Host=db.test.invalid;Database=pnmt;Username=pnmt;Password=inutilise",
            ["Pnmt:Messaging:Host"] = "rabbit.test.invalid",
            ["Pnmt:Messaging:UserName"] = "pnmt",
            ["Pnmt:Messaging:Password"] = "inutilise",
            [SeedSettings.AccountPasswordKey] = Password,
        };

        var (exitCode, output) = await ApiProcess.RunAsync("--seed-demo", settings, TestContext.Current.CancellationToken);

        exitCode.ShouldBe(1, output);
        output.ShouldContain(SeedSettings.EnabledKey);
        output.ShouldNotContain(Password);
    }

    private static (SeedSettings? Settings, string? Refusal) Read(string? enabled, string? admin, string? account) =>
        SeedSettings.Read(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [SeedSettings.EnabledKey] = enabled,
                [SeedSettings.NationalAdminPasswordKey] = admin,
                [SeedSettings.AccountPasswordKey] = account,
            })
            .Build());
}
