using System.Text.Json;
using Pnmt.Access.Contracts.IntegrationEvents;
using Shouldly;

namespace Pnmt.IntegrationTests.Notification;

/// <summary><c>endDate</c> est facultatif : un message émis sans lui reste lu.</summary>
public sealed class RoleRevokedCompatibilityTests
{
    [Fact]
    public void A_revocation_without_end_date_is_still_read()
    {
        var id = Guid.NewGuid();

        var payload = JsonSerializer.Deserialize<RoleRevokedV1>(
            $$"""{"assignmentId":"{{id}}","userId":"{{id}}","role":"validator","reason":"expired"}""",
            JsonSerializerOptions.Web);

        payload.ShouldBe(new RoleRevokedV1(id, id, "validator", "expired"));
    }
}
