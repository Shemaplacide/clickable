using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clickable.Core.Settings;

/// <summary>
/// Writes enums as names and reads unknown names (for example from a newer version of Clickable) as the
/// enum's default value instead of failing the whole file. <see cref="SettingsValidator"/> then applies the
/// real default for that setting.
/// </summary>
internal sealed class TolerantEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(TolerantEnumConverter<>).MakeGenericType(typeToConvert))!;

    private sealed class TolerantEnumConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String
                && Enum.TryParse(reader.GetString(), ignoreCase: true, out TEnum value)
                && Enum.IsDefined(value))
            {
                return value;
            }

            reader.Skip();
            return (TEnum)Enum.ToObject(typeof(TEnum), -1);
        }

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
