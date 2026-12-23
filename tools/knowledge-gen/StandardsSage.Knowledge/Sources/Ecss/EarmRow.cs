// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// One row of the EARM, with the text of each cell as the workbook holds it. An empty cell is <c>null</c>.
    /// </summary>
    public sealed record EarmRow
    {
        /// <summary>Gets the name of the sheet the row is on.</summary>
        public required string Sheet { get; init; }

        /// <summary>Gets the row's number in the sheet, as Excel shows it.</summary>
        public required int RowNumber { get; init; }

        /// <summary>Gets the status of the standard.</summary>
        public required EarmStatus Status { get; init; }

        /// <summary>Gets the standard with its issue, revision and corrigendum.</summary>
        public string? Standard { get; init; }

        /// <summary>Gets the requirement number.</summary>
        public string? Number { get; init; }

        /// <summary>Gets the type: requirement, recommendation or permission.</summary>
        public string? Type { get; init; }

        /// <summary>Gets ECSS's own identifier, the IE PUID.</summary>
        public string? SourceId { get; init; }

        /// <summary>Gets the version of the requirement.</summary>
        public string? Version { get; init; }

        /// <summary>Gets what the revision did to the requirement.</summary>
        public string? ChangeStatus { get; init; }

        /// <summary>Gets the text.</summary>
        public string? Text { get; init; }

        /// <summary>Gets the notes, several of which can be in the one cell.</summary>
        public string? Notes { get; init; }
    }
}
