// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The source-generated contract of the answers that only the server gives.
    /// </summary>
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(EditionsAnswer))]
    [JsonSerializable(typeof(InstallAnswer))]
    [JsonSerializable(typeof(UseAnswer))]
    [JsonSerializable(typeof(RemoveAnswer))]
    internal sealed partial class McpJsonContext : JsonSerializerContext
    {
        /// <summary>Made on first use, from the options in the attribute above.</summary>
        private static readonly Lazy<McpJsonContext> LazyReadable = new(() => new McpJsonContext(
            new JsonSerializerOptions(Default!.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        /// <summary>Gets the contract to use, which leaves letters and symbols as they are.</summary>
        public static McpJsonContext Readable => LazyReadable.Value;
    }
}
