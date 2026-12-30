using System.Text;
using Pnmt.IntegrationTests.Fixtures.Contract;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

/// <summary>Le contrôle des réponses détecte ce qu'il annonce (REV-01-025).</summary>
public sealed class ApiContractTests
{
    private const string Json = "application/json; charset=utf-8";
    private const string ProblemJson = "application/problem+json";
    private const string Users = "/api/backoffice/v1/users";
    private const string User = """
        {"id":"0197a3f4-0000-7000-8000-000000000001","email":"compte@demo.example","displayName":"Compte","status":"active",
         "roleAssignments":[],"affiliations":[]}
        """;

    [Fact]
    public void Conforming_responses_produce_no_violation()
    {
        Check("GET", Users + "/0197a3f4-0000-7000-8000-000000000001", 200, Json, User).ShouldBeEmpty();
        Check("POST", Users, 422, ProblemJson, Problem("organization.invalid-move", 422)).ShouldBeEmpty();
        Check("POST", Users, 422, ProblemJson, Problem("validation.failed", 422, """,  "errors":{"email":["x"]} """))
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData("\"displayName\"", "\"display_name\"", "display_name")]
    [InlineData("\"displayName\"", "\"display_name\"", "'required' not respected (displayName)")]
    [InlineData("\"active\"", "\"gone\"", "'enum'")]
    [InlineData("\"affiliations\":[]", "\"affiliations\":[{}]", "'required'")]
    [InlineData("\"affiliations\":[]", "\"affiliations\":null", "'type'")]
    [InlineData("0197a3f4-0000-7000-8000-000000000001", "42", "'format'")]
    public void Body_that_departs_from_the_schema_is_detected(string from, string to, string expected)
    {
        var body = User.Replace(from, to, StringComparison.Ordinal);

        var violations = Check("GET", Users + "/0197a3f4-0000-7000-8000-000000000001", 200, Json, body);

        violations.ShouldContain(violation => violation.Contains(expected, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("POST", 422, ProblemJson, "validation.failed", "without 'errors'")]
    [InlineData("POST", 422, "application/json", "organization.invalid-move", "content type")]
    [InlineData("POST", 418, ProblemJson, "x", "status code not declared")]
    public void Error_that_departs_from_the_contract_is_detected(
        string method, int status, string contentType, string code, string expected)
    {
        Check(method, Users, status, contentType, Problem(code, status))
            .ShouldContain(violation => violation.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Success_on_an_operation_absent_from_the_contract_is_detected() =>
        Check("GET", "/api/backoffice/v1/unknown", 200, Json, "{}").ShouldHaveSingleItem();

    private static string Problem(string code, int status, string extra = "") =>
        $$"""{"type":"https://pnmt.ci/errors/{{code}}","title":"t","status":{{status}},"code":"{{code}}"{{extra}}}""";

    private static IReadOnlyList<string> Check(string method, string path, int status, string contentType, string body) =>
        ApiContract.Instance.Check(method, path, status, contentType, Encoding.UTF8.GetBytes(body));
}
