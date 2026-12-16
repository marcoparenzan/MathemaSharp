// Copyright (c) 2026 Marco Parenzan
// Licensed under the MIT License. See the LICENSE file in the project root.
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace MathemaSharp.Serialization;

/// <summary>
/// The JSON of a saved model, compiled into each library that saves one. A file says what it is (format, version, kind of model and
/// number type); numbers are strings in the invariant culture, so that every binary and decimal format, NaN and the infinities
/// come back exactly and the culture of the machine plays no part.
/// </summary>
internal static class ModelJson
{
    const string Format = "mathemasharp.model";
    const int Version = 1;

    public static void Save(Stream stream, string kind, Type? scalar, Action<Utf8JsonWriter> body)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteString("format", Format);
        writer.WriteNumber("version", Version);
        writer.WriteString("kind", kind);
        if (scalar is not null) writer.WriteString("scalar", scalar.Name);
        body(writer);
        writer.WriteEndObject();
    }

    /// <summary>Writes a file as a whole: a failure leaves the previous one as it was.</summary>
    public static void SaveFile(string path, Action<Stream> save)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Create(temporary)) save(stream);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    /// <summary>Checks the header and reads the model. Whatever is wrong in the content gives <see cref="InvalidDataException"/>.</summary>
    public static TModel Load<TModel>(Stream stream, string kind, Type? scalar, Func<JsonElement, TModel> body)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            Require(root.GetProperty("format").GetString() == Format, "This is not a saved model.");
            Require(root.GetProperty("version").GetInt32() == Version, "The model was saved by a different version of the format.");
            string? found = root.GetProperty("kind").GetString();
            Require(found == kind, $"The file holds a '{found}', not a '{kind}'.");
            if (scalar is not null)
            {
                string? saved = root.GetProperty("scalar").GetString();
                Require(saved == scalar.Name, $"The model was saved with {saved} numbers and is being loaded with {scalar.Name}.");
            }
            return body(root);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        {
            throw new InvalidDataException("The model file is damaged: " + e.Message, e);
        }
    }

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    static string Text<T>(T value) where T : INumberBase<T> => value.ToString(null, CultureInfo.InvariantCulture);

    static T Parse<T>(JsonElement e) where T : INumberBase<T> => T.Parse(e.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);

    public static void Number<T>(this Utf8JsonWriter writer, string name, T value) where T : INumberBase<T> => writer.WriteString(name, Text(value));

    public static void Numbers<T>(this Utf8JsonWriter writer, string name, ReadOnlySpan<T> values) where T : INumberBase<T>
    {
        writer.WriteStartArray(name);
        foreach (T v in values) writer.WriteStringValue(Text(v));
        writer.WriteEndArray();
    }

    public static void Integers(this Utf8JsonWriter writer, string name, IEnumerable<int> values)
    {
        writer.WriteStartArray(name);
        foreach (int v in values) writer.WriteNumberValue(v);
        writer.WriteEndArray();
    }

    public static void Objects<TItem>(this Utf8JsonWriter writer, string name, IEnumerable<TItem> items, Action<TItem> body)
    {
        writer.WriteStartArray(name);
        foreach (var item in items)
        {
            writer.WriteStartObject();
            body(item);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    public static int Integer(this JsonElement e, string name) => e.GetProperty(name).GetInt32();

    public static bool Flag(this JsonElement e, string name) => e.GetProperty(name).GetBoolean();

    public static T Number<T>(this JsonElement e, string name) where T : INumberBase<T> => Parse<T>(e.GetProperty(name));

    public static T[] Numbers<T>(this JsonElement e, string name) where T : INumberBase<T> => e.GetProperty(name).EnumerateArray().Select(Parse<T>).ToArray();

    public static int[] Integers(this JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();

    public static JsonElement[] Items(this JsonElement e, string name) => e.GetProperty(name).EnumerateArray().ToArray();
}
