using System.Text.Json.Serialization;

namespace RotMud.Server.Hosting;

/// <summary>Source-generated JSON for the health response, so the AOT artifact never reflects.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HealthSnapshot))]
internal sealed partial class HealthJsonContext : JsonSerializerContext;
