// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The source-generated contract of <c>knowledge/editions.json</c>. Its options are fixed, with LF
    /// line endings on every platform, so the same manifest always gives the same bytes.
    /// </summary>
    [JsonSourceGenerationOptions(WriteIndented = true, NewLine = "\n", RespectNullableAnnotations = true)]
    [JsonSerializable(typeof(EditionManifest))]
    internal sealed partial class EditionManifestJsonContext : JsonSerializerContext
    {
    }
}
