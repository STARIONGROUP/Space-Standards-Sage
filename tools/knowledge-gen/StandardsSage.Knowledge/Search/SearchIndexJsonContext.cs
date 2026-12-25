// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Search
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The source-generated contract of the search index. It is not indented: the index is large, and nobody
    /// reads it.
    /// </summary>
    [JsonSourceGenerationOptions(
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        UseStringEnumConverter = true,
        RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(SearchIndexDocument))]
    internal sealed partial class SearchIndexJsonContext : JsonSerializerContext
    {
    }
}
