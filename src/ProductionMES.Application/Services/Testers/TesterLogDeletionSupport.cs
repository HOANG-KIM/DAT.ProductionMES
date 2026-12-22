using System.Text.Json;
using System.Text.Json.Serialization;
using ProductionMES.Domain.Entities;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Serialize/deserialize snapshot của bản lưu trữ xoá log thông điện (US-44) — dùng chung cho xoá, lookup, ghi lại.</summary>
internal static class TesterLogDeletionSupport
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static TesterTestLog? ReadLog(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<TesterTestLog>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
