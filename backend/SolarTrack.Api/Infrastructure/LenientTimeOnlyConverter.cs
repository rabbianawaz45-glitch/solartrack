using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SolarTrack.Api.Infrastructure;

/// <summary>Accepts "09:00" and "09:00:00" (an HTML time input sends the first) and writes "09:00".</summary>
public class LenientTimeOnlyConverter : JsonConverter<TimeOnly>
{
    public override TimeOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (TimeOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)) return value;
        throw new JsonException("Enter a time such as 09:00.");
    }

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString("HH:mm", CultureInfo.InvariantCulture));
}
