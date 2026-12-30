using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pnmt.Access.Infrastructure;
using Shouldly;

namespace Pnmt.Access.UnitTests;

/// <summary>Chiffrement du numéro d'étudiant (D8, RG-039).</summary>
public sealed class StudentNumberProtectorTests
{
    private const string Number = "CI-TEST-000123";

    private static readonly Guid Request = Guid.CreateVersion7();

    [Fact]
    public void Value_is_encrypted_with_a_new_nonce_each_time()
    {
        var protector = Protector(Keys(1));

        var first = protector.Protect(Request, Number);
        var second = protector.Protect(Request, Number);

        protector.Unprotect(Request, first).ShouldBe(Number);
        first.AsSpan(2, 12).SequenceEqual(second.AsSpan(2, 12)).ShouldBeFalse();
        first.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Number)).ShouldBe(-1);
        first[0].ShouldBe((byte)1);
        first[1].ShouldBe((byte)1);
    }

    [Fact]
    public void Value_is_bound_to_its_request_and_cannot_be_altered()
    {
        var protector = Protector(Keys(1));
        var value = protector.Protect(Request, Number);

        protector.Unprotect(Guid.CreateVersion7(), value).ShouldBeNull();
        value[^1] ^= 1;
        protector.Unprotect(Request, value).ShouldBeNull();
        protector.Unprotect(Request, [1, 1, 0]).ShouldBeNull();
    }

    [Fact]
    public void Former_key_still_reads_after_a_rotation()
    {
        var options = Keys(1);
        var former = Protector(options).Protect(Request, Number);
        options.Keys[2] = NewKey();
        options.ActiveKeyId = 2;
        var rotated = Protector(options);

        rotated.Unprotect(Request, former).ShouldBe(Number);
        rotated.Protect(Request, Number)[1].ShouldBe((byte)2);

        options.Keys.Remove(1);
        rotated.Unprotect(Request, former).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("c2hvcnQ=")]
    [InlineData("pas-du-base64!")]
    public void Missing_or_malformed_key_is_refused_without_showing_it(string? key)
    {
        var options = new StudentNumberOptions();
        if (key is not null)
        {
            options.Keys[1] = key;
        }

        var result = new StudentNumberOptionsValidator().Validate(name: null, options);

        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldContain("Pnmt__StudentNumber__Keys__1");
        if (!string.IsNullOrEmpty(key))
        {
            result.FailureMessage.ShouldNotContain(key);
        }
    }

    [Fact]
    public void Keys_of_32_bytes_are_accepted()
    {
        new StudentNumberOptionsValidator().Validate(name: null, Keys(1)).Succeeded.ShouldBeTrue();
        new StudentNumberOptionsValidator().Validate(name: null, Keys(2)).Failed.ShouldBeTrue();
    }

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static StudentNumberOptions Keys(int id)
    {
        var options = new StudentNumberOptions();
        options.Keys[id] = NewKey();
        return options;
    }

    private static StudentNumberProtector Protector(StudentNumberOptions options) =>
        new(Options.Create(options), NullLogger<StudentNumberProtector>.Instance);
}
