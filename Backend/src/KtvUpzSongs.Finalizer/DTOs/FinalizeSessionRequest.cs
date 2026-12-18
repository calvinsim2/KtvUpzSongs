using System.Text.Json.Serialization;

namespace KtvUpzSongs.Finalizer.DTOs
{
    public sealed record FinalizeSessionRequest([property: JsonPropertyName("sessionId")] string? SessionId);
}
