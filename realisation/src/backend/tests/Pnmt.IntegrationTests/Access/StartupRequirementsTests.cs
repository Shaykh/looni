using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Secrets exigés au démarrage des hôtes (D8 ; recopie vers le fournisseur d'identité).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class StartupRequirementsTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    [Theory]
    [InlineData("")]
    [InlineData("c2hvcnQ=")]
    [InlineData("pas-du-base64!")]
    public void Api_does_not_start_without_a_valid_student_number_key(string key)
    {
        var failure = Should.Throw<Exception>(() => api.StartApi(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["Pnmt:StudentNumber:Keys:1"] = key }));

        var message = failure.ToString();
        message.ShouldContain("Pnmt__StudentNumber__Keys__1");
        if (key.Length > 0)
        {
            message.ShouldNotContain(key);
        }
    }

    [Fact]
    public void Api_does_not_start_without_the_identity_provider_configuration()
    {
        var failure = Should.Throw<Exception>(() => api.StartApi(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["Pnmt:Identity:AdminClientSecret"] = "" }));

        failure.ToString().ShouldContain("Pnmt__Identity__AdminClientSecret");
    }

    [Fact]
    public async Task Migration_needs_no_identity_provider_configuration()
    {
        var (exitCode, output) = await ApiProcess.MigrateAsync(
            api.Settings["ConnectionStrings:Pnmt"]!, TestContext.Current.CancellationToken);

        exitCode.ShouldBe(0, output);
    }

    [Fact]
    public async Task Bootstrap_is_refused_with_a_clear_message_without_the_identity_provider_configuration()
    {
        const string Email = "premier-admin@demo.example";
        var settings = new Dictionary<string, string?>(api.Settings, StringComparer.Ordinal)
        {
            ["PNMT_BOOTSTRAP_ADMIN_EMAIL"] = Email,
        };

        var (exitCode, output) = await ApiProcess.RunAsync(
            "--bootstrap-admin", settings, TestContext.Current.CancellationToken);

        exitCode.ShouldBe(1, output);
        output.ShouldContain("Pnmt__Identity__AdminClientSecret");
        output.ShouldNotContain(Email);
    }

    [Fact]
    public void Worker_does_not_start_without_the_identity_provider_configuration()
    {
        var failure = Should.Throw<Exception>(() => api.StartWorker(
            "ocr",
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["Pnmt:Identity:AdminClientSecret"] = "" }));

        failure.ToString().ShouldContain("Pnmt__Identity__AdminClientSecret");
    }
}
