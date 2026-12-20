using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Eendraad.Core.Import;

/// <summary>Reads photos of a distribution board with a vision model over the Anthropic Messages API (the user's own API key).</summary>
public sealed class AnthropicBoardReader
{
    public const string DefaultModel = "claude-sonnet-5-5";
    const string Endpoint = "https://api.anthropic.com/v1/messages";
    const string ToolName = "report_board";

    readonly HttpClient _http;
    readonly string _apiKey;
    readonly string _model;

    public AnthropicBoardReader(HttpClient http, string apiKey, string model = DefaultModel)
    {
        _http = http; _apiKey = apiKey; _model = model;
    }

    public async Task<BoardDescription> ReadAsync(IReadOnlyList<(byte[] Bytes, string MediaType)> photos, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(BuildRequest(photos).ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        using var response = await _http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"The model service answered {(int)response.StatusCode}: {body}");
        return ParseResponse(body);
    }

    internal JsonObject BuildRequest(IReadOnlyList<(byte[] Bytes, string MediaType)> photos)
    {
        var content = new JsonArray();
        foreach (var (bytes, mediaType) in photos)
            content.Add(new JsonObject
            {
                ["type"] = "image",
                ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = mediaType, ["data"] = Convert.ToBase64String(bytes) },
            });
        content.Add(new JsonObject { ["type"] = "text", ["text"] = "Read this Belgian electrical distribution board and report it with the tool." });
        return new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 4096,
            ["system"] = Prompt,
            ["tools"] = new JsonArray(new JsonObject
            {
                ["name"] = ToolName,
                ["description"] = "Report the differentials and circuit breakers found on the board.",
                ["input_schema"] = JsonNode.Parse(Schema),
            }),
            ["tool_choice"] = new JsonObject { ["type"] = "tool", ["name"] = ToolName },
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = content }),
        };
    }

    internal static BoardDescription ParseResponse(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new InvalidDataException("Empty response.");
        var tool = (root["content"] as JsonArray)?.FirstOrDefault(c => c?["type"]?.GetValue<string>() == "tool_use")
                   ?? throw new InvalidDataException("The model did not report a board.");
        return BoardDescription.Parse(tool["input"]!.ToJsonString());
    }

    const string Prompt =
        "You read photos of Belgian electrical distribution boards for an installer. " +
        "Report every differential (residual current device) and the circuit breakers under it, left to right. A breaker that feeds a subboard (a second row of breakers behind its own differential) reports that subboard under 'feeds' instead of listing it as a separate differential. " +
        "Copy circuit labels exactly as written (usually Dutch or French). Leave a field out when you cannot read it; never guess a number. " +
        "List in 'uncertain' every field of a circuit that is blurry, partly hidden or inferred. Use 'remarks' for rows you cannot see or anything the user should check.";

    internal const string Schema = """
    {
      "type": "object",
      "$defs": {
        "differential": {
          "type": "object",
          "properties": {
            "rating_a": { "type": "integer" },
            "sensitivity_ma": { "type": "integer", "description": "usually 30, 100 or 300" },
            "type": { "type": "string", "enum": ["Type A", "Type AC", "Type B", "Type F"] },
            "circuits": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "name": { "type": "string", "description": "the label or letter on the board, as written" },
                  "rating_a": { "type": "integer" },
                  "curve": { "type": "string", "enum": ["B", "C", "D"] },
                  "cable_type": { "type": "string", "description": "for example VOB, XVB, EXVB; only if visible" },
                  "cross_section_mm2": { "type": "string", "description": "for example 1.5 or 2.5; only if visible" },
                  "uncertain": { "type": "array", "items": { "type": "string", "enum": ["name", "rating_a", "curve", "cable_type", "cross_section_mm2"] } },
                  "feeds": { "type": "array", "description": "only when this breaker feeds a subboard: the differential(s) of that subboard, with their own circuits", "items": { "$ref": "#/$defs/differential" } }
                },
                "required": ["name"]
              }
            }
          },
          "required": ["circuits"]
        }
      },
      "properties": {
        "differentials": { "type": "array", "items": { "$ref": "#/$defs/differential" } },
        "remarks": { "type": "string" }
      },
      "required": ["differentials"]
    }
    """;
}
