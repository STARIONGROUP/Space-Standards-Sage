// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The source-generated contract of what a query gives and takes. The command line and the MCP server both
    /// write with it, so an answer is the same JSON in both.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        UseStringEnumConverter = true,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(StatusAnswer))]
    [JsonSerializable(typeof(EditionsAnswer))]
    [JsonSerializable(typeof(QueryResult<IReadOnlyList<StandardRecord>>), TypeInfoPropertyName = "StandardsResult")]
    [JsonSerializable(typeof(QueryResult<StandardAnswer>))]
    [JsonSerializable(typeof(QueryResult<RequirementAnswer>))]
    [JsonSerializable(typeof(QueryResult<DefinitionsAnswer>))]
    [JsonSerializable(typeof(QueryResult<SearchAnswer>))]
    [JsonSerializable(typeof(QueryResult<TopicAnswer>))]
    [JsonSerializable(typeof(QueryResult<ChecklistAnswer>))]
    [JsonSerializable(typeof(QueryResult<ReviewCheck>))]
    [JsonSerializable(typeof(QueryResult<ComparisonAnswer>))]
    [JsonSerializable(typeof(QueryResult<EditionComparison>))]
    [JsonSerializable(typeof(QueryResult<ResolvedAddress>))]
    [JsonSerializable(typeof(IReadOnlyList<ReviewItem>))]
    public sealed partial class QueryJsonContext : JsonSerializerContext
    {
        /// <summary>Made on first use, from the options in the attribute above.</summary>
        private static readonly Lazy<QueryJsonContext> LazyReadable = new(() => new QueryJsonContext(
            new JsonSerializerOptions(Default!.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        /// <summary>
        /// Gets the contract to use. It leaves letters, symbols and angle brackets as they are, so a quotation
        /// can be read. The answers are never put in a web page unescaped.
        /// </summary>
        public static QueryJsonContext Readable => LazyReadable.Value;
    }
}
