using System.Text.Json;
using System.Text.Json.Serialization;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

/// <summary>
/// Accepts a rect as <c>[x, y, width, height]</c> or <c>{ "x": …, "y": …, "width": …, "height": … }</c>.
/// </summary>
public sealed class JsonConverter_WorkflowScreenshotRect : JsonConverter<Model_WorkflowScreenshotRect>
{
    public override Model_WorkflowScreenshotRect Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var values = new float[4];
            var index = 0;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    break;
                }

                if (index >= values.Length || reader.TokenType != JsonTokenType.Number)
                {
                    throw new JsonException("A rect must be an array of four numbers: [x, y, width, height].");
                }

                values[index++] = reader.GetSingle();
            }

            if (index != 4)
            {
                throw new JsonException("A rect must contain exactly four numbers: [x, y, width, height].");
            }

            return new Model_WorkflowScreenshotRect(values[0], values[1], values[2], values[3]);
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            float? x = null;
            float? y = null;
            float? width = null;
            float? height = null;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("Expected a property name in a rect object.");
                }

                var name = reader.GetString();
                reader.Read();
                switch (name?.ToLowerInvariant())
                {
                    case "x":
                        x = reader.GetSingle();
                        break;
                    case "y":
                        y = reader.GetSingle();
                        break;
                    case "width":
                        width = reader.GetSingle();
                        break;
                    case "height":
                        height = reader.GetSingle();
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if (x is null || y is null || width is null || height is null)
            {
                throw new JsonException("A rect object requires x, y, width, and height.");
            }

            return new Model_WorkflowScreenshotRect(x.Value, y.Value, width.Value, height.Value);
        }

        throw new JsonException("A rect must be [x, y, width, height] or an object with x, y, width, height.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        Model_WorkflowScreenshotRect value,
        JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Width);
        writer.WriteNumberValue(value.Height);
        writer.WriteEndArray();
    }
}

/// <summary>
/// Accepts a point as <c>[x, y]</c> or <c>{ "x": …, "y": … }</c>.
/// </summary>
public sealed class JsonConverter_WorkflowScreenshotPoint : JsonConverter<Model_WorkflowScreenshotPoint>
{
    public override Model_WorkflowScreenshotPoint Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var values = new float[2];
            var index = 0;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndArray)
                {
                    break;
                }

                if (index >= values.Length || reader.TokenType != JsonTokenType.Number)
                {
                    throw new JsonException("A point must be an array of two numbers: [x, y].");
                }

                values[index++] = reader.GetSingle();
            }

            if (index != 2)
            {
                throw new JsonException("A point must contain exactly two numbers: [x, y].");
            }

            return new Model_WorkflowScreenshotPoint(values[0], values[1]);
        }

        if (reader.TokenType == JsonTokenType.StartObject)
        {
            float? x = null;
            float? y = null;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException("Expected a property name in a point object.");
                }

                var name = reader.GetString();
                reader.Read();
                switch (name?.ToLowerInvariant())
                {
                    case "x":
                        x = reader.GetSingle();
                        break;
                    case "y":
                        y = reader.GetSingle();
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if (x is null || y is null)
            {
                throw new JsonException("A point object requires x and y.");
            }

            return new Model_WorkflowScreenshotPoint(x.Value, y.Value);
        }

        throw new JsonException("A point must be [x, y] or an object with x and y.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        Model_WorkflowScreenshotPoint value,
        JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
