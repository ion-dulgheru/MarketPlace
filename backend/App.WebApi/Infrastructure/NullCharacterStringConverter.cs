using System.Text.Json;
using System.Text.Json.Serialization;

namespace App.WebApi.Infrastructure;

/// <summary>
/// Rejects JSON strings that contain a NUL character (\u0000). PostgreSQL cannot store it in a
/// text column, so it would otherwise reach the database and fail there with a 500.
/// A rejected value leaves the body unbound and <see cref="InvalidBodyFilter"/> answers 400.
/// </summary>
public sealed class NullCharacterStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        if (value is not null && value.Contains('\0'))
        {
            throw new JsonException("Text values must not contain NUL characters.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
