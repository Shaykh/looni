using System.Text.Json.Serialization;

namespace Pnmt.SharedKernel.Messaging;

/// <summary>Classification la plus élevée du payload (catalogue des événements §3).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataClassification>))]
public enum DataClassification
{
    [JsonStringEnumMemberName("public")]
    Public,

    [JsonStringEnumMemberName("internal")]
    Internal,

    [JsonStringEnumMemberName("personal")]
    Personal,

    [JsonStringEnumMemberName("restricted")]
    Restricted,
}
