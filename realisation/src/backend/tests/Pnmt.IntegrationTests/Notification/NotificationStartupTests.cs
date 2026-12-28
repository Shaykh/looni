using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Seul le profil <c>background</c> exige de quoi envoyer les courriels.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class NotificationStartupTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    [Theory]
    [InlineData("Pnmt:Smtp:Host", "", "Pnmt__Smtp__Host")]
    [InlineData("Pnmt:Smtp:From", "pas une adresse", "Pnmt__Smtp__From")]
    [InlineData("Pnmt:Smtp:TimeoutSeconds", "120", "Pnmt:Smtp is incomplete")]
    [InlineData("Pnmt:Notification:PortalBaseUrl", "", "Pnmt__Notification__PortalBaseUrl")]
    [InlineData("Pnmt:Notification:BackofficeBaseUrl", "/relatif", "Pnmt__Notification__BackofficeBaseUrl")]
    public void Background_worker_does_not_start_without_the_delivery_configuration(
        string key, string value, string message)
    {
        var failure = Should.Throw<Exception>(() => api.StartWorker(
            "background", new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = value }));

        failure.ToString().ShouldContain(message);
    }

    [Theory]
    [InlineData("Production", "None", "")]
    [InlineData("Production", "Auto", "")]
    [InlineData("Production", "StartTlsWhenAvailable", "")]
    [InlineData("Test", "None", "compte-smtp")]
    [InlineData("Development", "None", "compte-smtp")]
    public void Background_worker_does_not_start_without_encryption(
        string environment, string security, string userName)
    {
        var failure = Should.Throw<Exception>(() => api.StartWorker("background", Smtp(environment, security, userName)));

        failure.ToString().ShouldContain("Pnmt__Smtp__Security");
    }

    [Theory]
    [InlineData("Production", "StartTls", "compte-smtp")]
    [InlineData("Production", "SslOnConnect", "")]
    [InlineData("Development", "None", "")]
    public void Background_worker_starts_with_an_accepted_connection_security(
        string environment, string security, string userName) =>
        Should.NotThrow(() => api.StartWorker("background", Smtp(environment, security, userName)));

    private static Dictionary<string, string?> Smtp(string environment, string security, string userName) =>
        new(StringComparer.Ordinal)
        {
            ["environment"] = environment,
            ["Pnmt:Smtp:Security"] = security,
            ["Pnmt:Smtp:UserName"] = userName,
            ["Pnmt:Smtp:Password"] = userName.Length == 0 ? "" : Guid.NewGuid().ToString("N"),
        };

    [Fact]
    public void Other_profiles_and_the_api_need_no_smtp_server()
    {
        var none = new Dictionary<string, string?>(StringComparer.Ordinal) { ["Pnmt:Smtp:Host"] = "" };

        Should.NotThrow(() => api.StartWorker("ocr", none));
        Should.NotThrow(() => api.StartApi(none));
    }
}
