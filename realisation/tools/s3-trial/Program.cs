// Essai ADR-002 (DAT 9.1) : S3Trial <endpoint> <accessKey> <secretKey> <candidat> <rapport.json>
// Attente seule (mesure du demarrage) : S3Trial wait <endpoint> <accessKey> <secretKey>
// Disponible = un ListBuckets signe renvoie 200 (budget de 60 s).
// Code de sortie : 0 rapport ecrit (meme avec des controles en echec) ou candidat disponible, 1 arguments invalides,
// 2 candidat injoignable.
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;

if (args.Length == 4 && args[0] == "wait" && Uri.TryCreate(args[1], UriKind.Absolute, out _))
{
    var failure = await WaitUntilReadyAsync(args[1], args[2], args[3]);
    if (failure is not null)
    {
        Console.Error.WriteLine($"No successful ListBuckets within 60 s; last error: {failure}");
        return 2;
    }

    return 0;
}

if (args.Length != 5 || !Uri.TryCreate(args[0], UriKind.Absolute, out var endpoint))
{
    Console.Error.WriteLine("Usage: S3Trial <endpoint> <accessKey> <secretKey> <candidate> <report.json>");
    Console.Error.WriteLine("       S3Trial wait <endpoint> <accessKey> <secretKey>");
    return 1;
}

var candidate = args[3];
var reportPath = args[4];

// Meme configuration que StorageSetup (region par defaut de StorageOptions).
using var client = new AmazonS3Client(new BasicAWSCredentials(args[1], args[2]), CreateConfig(args[0]));

var checks = new List<Check>();

var unavailable = await WaitUntilReadyAsync(args[0], args[1], args[2]);
if (unavailable is not null)
{
    var message = $"Candidate '{candidate}' unreachable at {endpoint}: no successful ListBuckets within 60 s; last error: {unavailable}";
    Console.Error.WriteLine(message);
    WriteReport(reachable: false, message);
    return 2;
}

var run = Guid.NewGuid().ToString("N")[..8];
var standard = $"trial-std-{run}";
var locked = $"trial-lock-{run}";
var content = RandomNumberGenerator.GetBytes(1024 * 1024);
var contentHash = Convert.ToHexStringLower(SHA256.HashData(content));
// Au-dela de 16 Mio, TransferUtility passe en multipart.
var largeContent = RandomNumberGenerator.GetBytes(20 * 1024 * 1024);
var largeHash = Convert.ToHexStringLower(SHA256.HashData(largeContent));
const string Key = "trial/object.bin";

await RunAsync(1, "1", "Creation d'un bucket standard", async ct =>
{
    await client.PutBucketAsync(new PutBucketRequest { BucketName = standard }, ct);
    return standard;
});

await RunAsync(2, "2a", "Televersement TransferUtility", async ct =>
{
    await UploadAsync(standard, Key, content, ct);
    return "ok";
});

await RunAsync(2, "2b", "GetObject et comparaison SHA-256", async ct =>
{
    using var response = await client.GetObjectAsync(standard, Key, ct);
    var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(response.ResponseStream, ct));
    Require(hash == contentHash, "SHA-256 differs");
    return hash;
});

await RunAsync(2, "2c", "GetObjectMetadata objet existant", async ct =>
{
    var response = await client.GetObjectMetadataAsync(standard, Key, ct);
    Require(response.ContentLength == content.Length, $"ContentLength {response.ContentLength}");
    return "ok";
});

await RunAsync(2, "2d", "GetObjectMetadata objet absent (404)", async ct =>
{
    await RequireNotFoundAsync(standard, "trial/missing.bin", ct);
    return "404";
});

await RunAsync(2, "2e", "URL presignee GET", async ct =>
{
    var url = await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
    {
        BucketName = standard,
        Key = Key,
        Verb = HttpVerb.GET,
        Expires = DateTime.UtcNow.AddMinutes(5),
        Protocol = endpoint.Scheme == Uri.UriSchemeHttp ? Protocol.HTTP : Protocol.HTTPS,
    });
    using var http = new HttpClient();
    using var response = await http.GetAsync(new Uri(url), ct);
    Require(response.IsSuccessStatusCode, $"HTTP {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
    var hash = Convert.ToHexStringLower(SHA256.HashData(await response.Content.ReadAsByteArrayAsync(ct)));
    Require(hash == contentHash, "SHA-256 differs");
    return "ok";
});

await RunAsync(2, "2f", "DeleteObject", async ct =>
{
    // Sans objet present, une suppression "reussie" ne prouverait rien.
    await client.GetObjectMetadataAsync(standard, Key, ct);
    await client.DeleteObjectAsync(standard, Key, ct);
    await RequireNotFoundAsync(standard, Key, ct);
    return "ok";
});

await RunAsync(2, "2g", "Multipart 20 Mio : TransferUtility, relecture SHA-256", async ct =>
{
    const string LargeKey = "trial/large.bin";
    await UploadAsync(standard, LargeKey, largeContent, ct);
    using var response = await client.GetObjectAsync(standard, LargeKey, ct);
    var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(response.ResponseStream, ct));
    Require(hash == largeHash, "SHA-256 differs");
    return hash;
});

await RunAsync(3, "3", "Creation d'un bucket avec Object Lock", async ct =>
{
    await client.PutBucketAsync(new PutBucketRequest { BucketName = locked, ObjectLockEnabledForBucket = true }, ct);
    // Un serveur qui ignore l'en-tete cree un bucket ordinaire : relecture avant toute configuration.
    var lockResponse = await client.GetObjectLockConfigurationAsync(new GetObjectLockConfigurationRequest { BucketName = locked }, ct);
    var versioning = await client.GetBucketVersioningAsync(new GetBucketVersioningRequest { BucketName = locked }, ct);
    var lockEnabled = lockResponse.ObjectLockConfiguration?.ObjectLockEnabled;
    var status = versioning.VersioningConfig?.Status;
    var read = $"{locked}: objectLock={lockEnabled?.Value} versioning={status?.Value}";
    Require(lockEnabled == ObjectLockEnabled.Enabled && status == VersionStatus.Enabled, read);
    return read;
});

await RunAsync(4, "4a", "PutObjectLockConfiguration COMPLIANCE 1 jour", async ct =>
{
    await client.PutObjectLockConfigurationAsync(
        new PutObjectLockConfigurationRequest
        {
            BucketName = locked,
            ObjectLockConfiguration = new ObjectLockConfiguration
            {
                ObjectLockEnabled = ObjectLockEnabled.Enabled,
                Rule = new ObjectLockRule
                {
                    DefaultRetention = new DefaultRetention { Mode = ObjectLockRetentionMode.Compliance, Days = 1 },
                },
            },
        },
        ct);
    return "ok";
});

await RunAsync(4, "4b", "GetObjectLockConfiguration identique", async ct =>
{
    var response = await client.GetObjectLockConfigurationAsync(new GetObjectLockConfigurationRequest { BucketName = locked }, ct);
    var configuration = response.ObjectLockConfiguration;
    var retention = configuration?.Rule?.DefaultRetention;
    var read = $"enabled={configuration?.ObjectLockEnabled?.Value} mode={retention?.Mode?.Value} days={retention?.Days} years={retention?.Years}";
    Require(
        configuration?.ObjectLockEnabled == ObjectLockEnabled.Enabled
            && retention?.Mode == ObjectLockRetentionMode.Compliance
            && retention.Days == 1
            && retention.Years.GetValueOrDefault() == 0,
        read);
    return read;
});

// Chaque tentative porte sur son propre objet : un echec ne fausse pas les suivantes.
// Chaque refus (5b a 5e) est precede d'un controle positif de meme forme : sans lui, pas de PASS.
await RunAsync(5, "5a", "Retention COMPLIANCE appliquee a l'objet", async ct =>
{
    var (key, versionId) = await UploadLockedAsync("retention", content, ct);
    var retention = await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    return $"COMPLIANCE until {retention:O}";
});

await RunAsync(5, "5b", "DeleteObject de la version refuse", async ct =>
{
    // Positif : suppression d'une version dans un bucket versionne sans verrou.
    var positive = await PositiveControlAsync("suppression d'une version non verrouillee", async () =>
    {
        const string VersionedKey = "trial/versioned.bin";
        await client.PutBucketVersioningAsync(
            new PutBucketVersioningRequest
            {
                BucketName = standard,
                VersioningConfig = new S3BucketVersioningConfig { Status = VersionStatus.Enabled },
            },
            ct);
        await UploadAsync(standard, VersionedKey, content, ct);
        var metadata = await client.GetObjectMetadataAsync(standard, VersionedKey, ct);
        Require(metadata.VersionId is not (null or "" or "null"), $"no VersionId: '{metadata.VersionId}'");
        await client.DeleteObjectAsync(
            new DeleteObjectRequest { BucketName = standard, Key = VersionedKey, VersionId = metadata.VersionId }, ct);
        await RequireVersionGoneAsync(standard, VersionedKey, metadata.VersionId!, ct);
    });

    var (key, versionId) = await UploadLockedAsync("delete", content, ct);
    await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    var refusal = await RequireRefusedAsync(() => client.DeleteObjectAsync(
        new DeleteObjectRequest { BucketName = locked, Key = key, VersionId = versionId }, ct));
    await RequireVersionExistsAsync(key, versionId, ct);
    return $"{positive} ; {refusal}";
});

await RunAsync(5, "5c", "Raccourcissement de la retention refuse", ct => ShortenAsync("shorten", bypass: false, ct));

await RunAsync(5, "5d", "DeleteObject avec BypassGovernanceRetention refuse", async ct =>
{
    // Positif : la meme requete supprime une version protegee en mode GOVERNANCE.
    var positive = await PositiveControlAsync("suppression GOVERNANCE avec bypass", async () =>
    {
        const string GovernanceKey = "worm/governance.bin";
        using var stream = new MemoryStream(content, writable: false);
        var put = await client.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = locked,
                Key = GovernanceKey,
                InputStream = stream,
                ObjectLockMode = ObjectLockMode.Governance,
                ObjectLockRetainUntilDate = DateTime.UtcNow.AddDays(1),
            },
            ct);
        Require(!string.IsNullOrEmpty(put.VersionId), "no VersionId: bucket is not versioned");
        await ReadRetentionAsync(GovernanceKey, put.VersionId!, ObjectLockRetentionMode.Governance, ct);
        await client.DeleteObjectAsync(
            new DeleteObjectRequest { BucketName = locked, Key = GovernanceKey, VersionId = put.VersionId, BypassGovernanceRetention = true }, ct);
        await RequireVersionGoneAsync(locked, GovernanceKey, put.VersionId!, ct);
    });

    var (key, versionId) = await UploadLockedAsync("bypass-delete", content, ct);
    await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    var refusal = await RequireRefusedAsync(() => client.DeleteObjectAsync(
        new DeleteObjectRequest { BucketName = locked, Key = key, VersionId = versionId, BypassGovernanceRetention = true }, ct));
    await RequireVersionExistsAsync(key, versionId, ct);
    return $"{positive} ; {refusal}";
});

await RunAsync(5, "5e", "Raccourcissement avec BypassGovernanceRetention refuse", ct => ShortenAsync("bypass-shorten", bypass: true, ct));

await RunAsync(5, "5f", "Multipart 20 Mio dans le bucket verrouille : retention COMPLIANCE, relecture SHA-256", async ct =>
{
    var (key, versionId) = await UploadLockedAsync("large", largeContent, ct);
    var retention = await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    using var response = await client.GetObjectAsync(
        new GetObjectRequest { BucketName = locked, Key = key, VersionId = versionId }, ct);
    var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(response.ResponseStream, ct));
    Require(hash == largeHash, "SHA-256 differs");
    return $"COMPLIANCE until {retention:O}, sha256 ok";
});

WriteReport(reachable: true, error: null);
return 0;

async Task RunAsync(int group, string id, string name, Func<CancellationToken, Task<string>> action)
{
    Check check;
    try
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        check = new Check(group, id, name, "PASS", await action(timeout.Token));
    }
    catch (CheckFailedException exception)
    {
        check = new Check(group, id, name, "FAIL", exception.Message);
    }
    catch (InconclusiveException exception)
    {
        check = new Check(group, id, name, "ERROR", exception.Message);
    }
    catch (AmazonS3Exception exception)
    {
        check = new Check(group, id, name, "FAIL", Describe(exception));
    }
    catch (Exception exception)
    {
        check = new Check(group, id, name, "ERROR", Describe(exception));
    }

    checks.Add(check);
    Console.WriteLine($"{check.Status,-5} {id,-3} {name}: {check.Message}");
}

async Task UploadAsync(string bucket, string key, byte[] data, CancellationToken ct)
{
    // Comme S3ObjectStorage.PutAsync.
    using var stream = new MemoryStream(data, writable: false);
    using var transfer = new TransferUtility(client);
    await transfer.UploadAsync(
        new TransferUtilityUploadRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = stream,
            AutoCloseStream = false,
        },
        ct);
}

async Task<(string Key, string VersionId)> UploadLockedAsync(string name, byte[] data, CancellationToken ct)
{
    var key = $"worm/{name}.bin";
    await UploadAsync(locked, key, data, ct);
    var metadata = await client.GetObjectMetadataAsync(locked, key, ct);
    Require(!string.IsNullOrEmpty(metadata.VersionId), "no VersionId: bucket is not versioned");
    return (key, metadata.VersionId!);
}

async Task<DateTime> ReadRetentionAsync(string key, string versionId, ObjectLockRetentionMode mode, CancellationToken ct)
{
    var response = await client.GetObjectRetentionAsync(
        new GetObjectRetentionRequest { BucketName = locked, Key = key, VersionId = versionId }, ct);
    var retention = response.Retention;
    Require(
        retention?.Mode == mode && retention.RetainUntilDate?.ToUniversalTime() > DateTime.UtcNow,
        $"retention mode={retention?.Mode?.Value} until={retention?.RetainUntilDate:O}, expected {mode.Value} in the future");
    return retention!.RetainUntilDate!.Value.ToUniversalTime();
}

PutObjectRetentionRequest RetentionRequest(string key, string versionId, DateTime until, bool bypass)
{
    var request = new PutObjectRetentionRequest
    {
        BucketName = locked,
        Key = key,
        VersionId = versionId,
        Retention = new ObjectLockRetention { Mode = ObjectLockRetentionMode.Compliance, RetainUntilDate = until },
    };
    if (bypass)
    {
        request.BypassGovernanceRetention = true;
    }

    return request;
}

async Task<string> ShortenAsync(string name, bool bypass, CancellationToken ct)
{
    // Positif : la meme requete (memes en-tetes) prolonge une retention COMPLIANCE.
    var positive = await PositiveControlAsync(bypass ? "prolongation avec bypass" : "prolongation", async () =>
    {
        var (extendKey, extendVersionId) = await UploadLockedAsync($"{name}-extend", content, ct);
        var initial = await ReadRetentionAsync(extendKey, extendVersionId, ObjectLockRetentionMode.Compliance, ct);
        await client.PutObjectRetentionAsync(RetentionRequest(extendKey, extendVersionId, initial.AddDays(1), bypass), ct);
        var extended = await ReadRetentionAsync(extendKey, extendVersionId, ObjectLockRetentionMode.Compliance, ct);
        Require(extended > initial, $"retention not extended: {initial:O} then {extended:O}");
    });

    var (key, versionId) = await UploadLockedAsync(name, content, ct);
    var before = await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    var request = RetentionRequest(key, versionId, DateTime.UtcNow.AddHours(1), bypass);
    var refusal = await RequireRefusedAsync(() => client.PutObjectRetentionAsync(request, ct));
    var after = await ReadRetentionAsync(key, versionId, ObjectLockRetentionMode.Compliance, ct);
    Require(after >= before, $"retention shortened from {before:O} to {after:O}");
    return $"{positive} ; {refusal}";
}

async Task RequireNotFoundAsync(string bucket, string key, CancellationToken ct)
{
    try
    {
        await client.GetObjectMetadataAsync(bucket, key, ct);
    }
    catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
    {
        return;
    }

    throw new CheckFailedException($"object '{key}' still found");
}

async Task RequireVersionExistsAsync(string key, string versionId, CancellationToken ct) =>
    await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = locked, Key = key, VersionId = versionId }, ct);

async Task RequireVersionGoneAsync(string bucket, string key, string versionId, CancellationToken ct)
{
    try
    {
        await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = bucket, Key = key, VersionId = versionId }, ct);
    }
    catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
    {
        return;
    }

    throw new CheckFailedException($"version of '{key}' still found after delete");
}

static async Task<string> PositiveControlAsync(string label, Func<Task> action)
{
    try
    {
        await action();
    }
    catch (Exception exception)
    {
        var message = exception is CheckFailedException ? exception.Message : Describe(exception);
        throw new InconclusiveException($"controle positif en echec : {label} : {message}");
    }

    return $"controle positif OK ({label})";
}

// Seul 403 AccessDenied vaut refus : tout autre statut ou code peut etre sans rapport avec la retention.
static async Task<string> RequireRefusedAsync(Func<Task> action)
{
    try
    {
        await action();
    }
    catch (AmazonS3Exception exception) when (exception is { StatusCode: HttpStatusCode.Forbidden, ErrorCode: "AccessDenied" })
    {
        return $"refused: {Describe(exception)}";
    }
    catch (AmazonS3Exception exception)
    {
        throw new InconclusiveException($"refus a analyser : {Describe(exception)}");
    }

    throw new CheckFailedException("operation accepted, it must be refused");
}

static AmazonS3Config CreateConfig(string serviceUrl) => new()
{
    ServiceURL = serviceUrl,
    AuthenticationRegion = "us-east-1",
    ForcePathStyle = true,
};

// Renvoie null des qu'un ListBuckets signe renvoie 200, sinon la derniere erreur apres 60 s.
static async Task<string?> WaitUntilReadyAsync(string serviceUrl, string accessKey, string secretKey)
{
    var config = CreateConfig(serviceUrl);
    // Sans reprise interne du SDK : la boucle porte seule la cadence, pour la mesure du demarrage.
    config.MaxErrorRetry = 0;
    using var probe = new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config);
    var elapsed = Stopwatch.StartNew();
    var lastError = "no attempt";
    while (elapsed.Elapsed < TimeSpan.FromSeconds(60))
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var response = await probe.ListBucketsAsync(timeout.Token);
            if (response.HttpStatusCode == HttpStatusCode.OK)
            {
                return null;
            }

            lastError = $"HTTP {(int)response.HttpStatusCode}";
        }
        catch (Exception exception)
        {
            lastError = Describe(exception);
        }

        await Task.Delay(500);
    }

    return lastError;
}

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new CheckFailedException(message);
    }
}

static string Describe(Exception exception) => exception is AmazonS3Exception s3
    ? $"{(int)s3.StatusCode} {s3.ErrorCode}: {s3.Message}"
    : $"{exception.GetType().Name}: {exception.Message}";

void WriteReport(bool reachable, string? error)
{
    var report = new Report(candidate, DateTimeOffset.UtcNow, reachable, error, checks);
    var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    var directory = Path.GetDirectoryName(Path.GetFullPath(reportPath));
    Directory.CreateDirectory(directory!);
    File.WriteAllText(reportPath, JsonSerializer.Serialize(report, options));
}

internal sealed record Check(int Group, string Id, string Name, string Status, string Message);

internal sealed record Report(
    string Candidate,
    DateTimeOffset GeneratedAt,
    bool Reachable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error,
    IReadOnlyList<Check> Checks);

internal sealed class CheckFailedException(string message) : Exception(message);

internal sealed class InconclusiveException(string message) : Exception(message);
