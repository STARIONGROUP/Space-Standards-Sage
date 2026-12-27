// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;

    using StandardsSage.Knowledge.Generation;

    /// <summary>
    /// The source-generated contract of the generated files. Its options are fixed, with LF line endings on
    /// every platform, so the same records always give the same bytes.
    /// </summary>
    [JsonSourceGenerationOptions(
        WriteIndented = true,
        NewLine = "\n",
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        UseStringEnumConverter = true,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(RequirementsDocument))]
    [JsonSerializable(typeof(StandardsDocument))]
    [JsonSerializable(typeof(GenerationReport))]
    [JsonSerializable(typeof(WordReport))]
    [JsonSerializable(typeof(TablesDocument))]
    [JsonSerializable(typeof(DefinitionsDocument))]
    internal sealed partial class RecordsJsonContext : JsonSerializerContext
    {
        /// <summary>Made on first use, from the options in the attribute above.</summary>
        private static readonly Lazy<RecordsJsonContext> LazyReadable = new(() => new RecordsJsonContext(
            new JsonSerializerOptions(Default!.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        /// <summary>
        /// Gets the contract to write with. It leaves letters, symbols and angle brackets as they are, so a
        /// person can read and search the files. They are never put in a web page unescaped.
        /// </summary>
        public static RecordsJsonContext Readable => LazyReadable.Value;

        /// <summary>Writes a document as text.</summary>
        /// <typeparam name="T">The type of the document.</typeparam>
        /// <param name="document">The document.</param>
        /// <param name="contract">Its contract, from <see cref="Readable"/>.</param>
        /// <returns>The JSON, ending in a line end.</returns>
        public static string Render<T>(T document, JsonTypeInfo<T> contract) =>
            JsonSerializer.Serialize(document, contract) + "\n";
    }
}
