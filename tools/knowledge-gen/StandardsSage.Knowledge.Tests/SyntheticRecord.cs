// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Makes a record of an invented requirement, for a test that needs no workbook.
    /// </summary>
    internal static class SyntheticRecord
    {
        public static RequirementRecord Of(string id, string text, string? clause = null, RequirementKind kind = RequirementKind.Requirement) => new()
        {
            Standard = "ECSS-X-ST-10",
            Issue = "C",
            Revision = 0,
            Corrigendum = 0,
            Number = null,
            SourceId = id,
            Kind = kind,
            Text = text,
            TextHash = string.Empty,
            Clause = clause,
            Status = StandardStatus.Active,
            Change = null,
            Flags = [],
            SymbolDifferences = [],
            Notes = [],
            References = [],
        };
    }
}
