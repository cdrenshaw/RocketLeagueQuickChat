using System.Text.Json;
using System.Text.Json.Serialization;

namespace RocketLeagueQuickChat.Infrastructure.Exchange;

/// <summary>
/// Source-generated JSON for the export file. Comments and trailing commas are allowed here as well as in the reader's
/// JsonDocumentOptions: Deserialize reads the element's bytes again with these options, comments included.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(ExportFileJson))]
internal sealed partial class ExchangeJsonContext : JsonSerializerContext;
