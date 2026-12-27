// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Turns the rows of an EARM into records, without losing one.
    /// </summary>
    /// <remarks>
    /// A row that is incomplete becomes a flagged record. A row that cannot be understood stops the
    /// generation: a value that no export had before means that the reading of it was never checked.
    /// </remarks>
    public static partial class EarmNormalizer
    {
        /// <summary>Makes the records of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="rows">The rows, in the order of the workbook.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>The records and the report.</returns>
        /// <exception cref="GenerationRefusedException">A row cannot be understood, or would be lost.</exception>
        public static NormalizedEarm Normalize(
            EditionId edition, IEnumerable<EarmRow> rows, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);
            ArgumentNullException.ThrowIfNull(rows);

            var standards = new SortedDictionary<StandardDesignation, StandardRows>();
            var rowsRead = 0;

            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowsRead++;

                var designation = Designation(row);

                if (!standards.TryGetValue(designation, out var standard))
                {
                    standards.Add(designation, standard = new StandardRows(designation, row.Status));
                }

                standard.Add(row);
            }

            var references = new EcssReferenceFinder(edition, standards.Values.Select(standard => standard.Index()));
            var documents = new List<RequirementsDocument>();

            foreach (var standard in standards.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();

                documents.Add(new RequirementsDocument
                {
                    Edition = edition.ToString(),
                    Designation = standard.Designation.ToString(),
                    Clauses = [],
                    Requirements = standard.Records(references),
                });
            }

            var counts = standards.Values.Zip(
                documents,
                (standard, document) => new StandardCounts(
                    document.Designation,
                    GenerationCounts.Of(standard.RowsRead, standard.RowsMerged, document.Requirements)));

            return new NormalizedEarm(
                new StandardsDocument
                {
                    Edition = edition.ToString(),
                    Standards =
                    [
                        .. standards.Values.Zip(
                            documents, (standard, document) => Standard(standard, document, standards.Values)),
                    ],
                },
                documents,
                GenerationReport.Build(
                    edition.ToString(),
                    rowsRead,
                    [.. counts],
                    [.. standards.Values.SelectMany(standard => standard.Differing)]));
        }

        /// <summary>Splits the notes of a cell on their markers.</summary>
        /// <param name="cell">The cell.</param>
        /// <returns>The notes, each with its marker. What comes before the first marker is one note.</returns>
        internal static IReadOnlyList<string> Notes(string? cell) =>
            [.. NoteStart().Split(TextForm.Stored(cell)).Select(note => note.Trim()).Where(note => note.Length > 0)];

        /// <summary>Whether a text is only the placeholder of a deleted requirement.</summary>
        /// <param name="text">The text, as stored.</param>
        /// <returns><c>false</c> when the text goes on after the marker.</returns>
        internal static bool IsPlaceholder(string text) => Placeholder().IsMatch(text);

        /// <summary>Makes the entry of a standard.</summary>
        /// <param name="designation">The standard.</param>
        /// <param name="status">Its status.</param>
        /// <param name="successor">The revision that replaces it, or <c>null</c>.</param>
        /// <param name="document">Its requirements.</param>
        /// <returns>The entry.</returns>
        internal static StandardRecord Standard(
            StandardDesignation designation, StandardStatus status, StandardDesignation? successor, RequirementsDocument document)
        {
            var parts = designation.Standard.Split('-');

            return new StandardRecord
            {
                Designation = document.Designation,
                Standard = designation.Standard,
                Issue = designation.Issue,
                Revision = designation.Revision,
                Corrigendum = designation.Corrigendum,
                Branch = parts[1],
                Discipline = $"{parts[1]}-{parts[3]}",
                Status = status,
                SupersededBy = successor?.ToString(),
                Counts = new SortedDictionary<RequirementKind, int>(
                    document.Requirements.CountBy(record => record.Kind).ToDictionary()),
            };
        }

        /// <summary>Makes the entry of a standard of the EARM.</summary>
        /// <param name="standard">The standard.</param>
        /// <param name="document">Its requirements.</param>
        /// <param name="all">Every standard of the edition.</param>
        /// <returns>The entry.</returns>
        private static StandardRecord Standard(
            StandardRows standard, RequirementsDocument document, IReadOnlyCollection<StandardRows> all)
        {
            var designation = standard.Designation;

            // The active one when there is one: an edition holds at most one, and it is the newest.
            var successor = standard.Status == StandardStatus.Active
                ? null
                : all.Where(other => other.Designation.Standard == designation.Standard
                        && other.Designation.CompareTo(designation) > 0)
                    .OrderBy(other => other.Status)
                    .ThenByDescending(other => other.Designation)
                    .FirstOrDefault();

            return Standard(designation, standard.Status, successor?.Designation, document);
        }

        /// <summary>Reads the standard of a row.</summary>
        /// <param name="row">The row.</param>
        /// <returns>The standard.</returns>
        /// <exception cref="GenerationRefusedException">It is not the name of an ECSS standard.</exception>
        private static StandardDesignation Designation(EarmRow row) =>
            StandardDesignation.TryParse(TextForm.Stored(row.Standard), out var designation)
            && EcssStandard().IsMatch(designation.Standard)
                ? designation
                : throw Refused(row, $"has '{row.Standard}' as its standard, which is not an ECSS standard with its issue");

        /// <summary>Reads the type of a row.</summary>
        /// <param name="row">The row.</param>
        /// <returns>The kind.</returns>
        /// <exception cref="GenerationRefusedException">The type is not known.</exception>
        private static RequirementKind Kind(EarmRow row) => TextForm.Stored(row.Type).ToUpperInvariant() switch
        {
            "REQUIREMENT" => RequirementKind.Requirement,
            "RECOMMENDATION" => RequirementKind.Recommendation,
            "PERMISSION" => RequirementKind.Permission,
            _ => throw Refused(row, $"has the type '{row.Type}', which is not known"),
        };

        /// <summary>Reads the change status of a row.</summary>
        /// <param name="row">The row.</param>
        /// <returns>The change, or <c>null</c> when the row gives none.</returns>
        /// <exception cref="GenerationRefusedException">The status is not known.</exception>
        private static RequirementChange? Change(EarmRow row) => TextForm.Stored(row.ChangeStatus).ToUpperInvariant() switch
        {
            "" => null,
            "CREATED" => RequirementChange.Created,
            "UNCHANGED" => RequirementChange.Unchanged,
            "NORMATIVE CHANGE" => RequirementChange.NormativeChange,
            "INFORMATIVE CHANGE" => RequirementChange.InformativeChange,
            "DELETED" => RequirementChange.Deleted,
            _ => throw Refused(row, $"has the change status '{row.ChangeStatus}', which is not known"),
        };

        /// <summary>Makes the refusal of a row.</summary>
        /// <param name="row">The row.</param>
        /// <param name="problem">What is wrong with it.</param>
        /// <returns>The exception to throw.</returns>
        private static GenerationRefusedException Refused(EarmRow row, string problem) =>
            new($"row {row.RowNumber} of sheet '{row.Sheet}' {problem}");

        /// <summary>An ECSS standard or adoption notice, without its issue.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\AECSS-[A-Z]-[A-Z]{2}-[0-9]{2}(?:-[0-9]{2})*\z", RegexOptions.CultureInvariant)]
        private static partial Regex EcssStandard();

        /// <summary>The start of a line that begins with the marker of a note.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"^(?=[ \t]*NOTE\b)", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
        private static partial Regex NoteStart();

        /// <summary>
        /// A placeholder, such as <c>&lt;&lt;deleted, moved to 5.2a&gt;&gt;</c>. A few have a bracket too
        /// little or the wrong way round. An annex number in it has brackets of its own.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\A[<>]{1,2}\s*deleted\b(?:[^<>\n]|<[0-9.]+>)*[<>]{0,2}\W*\z",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Placeholder();

        /// <summary>The rows of one standard.</summary>
        private sealed class StandardRows
        {
            /// <summary>The first row of each identifier, in the order of the workbook.</summary>
            private readonly OrderedDictionary<string, EarmRow> rows = new(StringComparer.Ordinal);

            /// <summary>Initializes a new instance of the <see cref="StandardRows"/> class.</summary>
            /// <param name="designation">The standard.</param>
            /// <param name="status">Its status.</param>
            public StandardRows(StandardDesignation designation, EarmStatus status)
            {
                this.Designation = designation;
                this.Status = status == EarmStatus.Current ? StandardStatus.Active : StandardStatus.Superseded;
            }

            /// <summary>Gets the standard.</summary>
            public StandardDesignation Designation { get; }

            /// <summary>Gets its status.</summary>
            public StandardStatus Status { get; }

            /// <summary>Gets how many rows were added.</summary>
            public int RowsRead { get; private set; }

            /// <summary>Gets how many of them were merged into an earlier one.</summary>
            public int RowsMerged { get; private set; }

            /// <summary>Gets the merged rows that differ from the earlier one.</summary>
            public List<DifferingDuplicate> Differing { get; } = [];

            /// <summary>Adds a row, or merges it into the one with the same identifier.</summary>
            /// <param name="row">The row.</param>
            /// <exception cref="GenerationRefusedException">
            /// The row has no identifier, contradicts the status of the standard, or shares its identifier with
            /// a requirement of another number.
            /// </exception>
            public void Add(EarmRow row)
            {
                this.RowsRead++;

                if (this.Status == StandardStatus.Active != (row.Status == EarmStatus.Current))
                {
                    throw Refused(row, $"contradicts the rows before it on whether {this.Designation} is current");
                }

                if (TextForm.Stored(row.SourceId) is not { Length: > 0 } sourceId)
                {
                    throw Refused(row, "has no identifier (IE PUID)");
                }

                if (this.rows.TryAdd(sourceId, row))
                {
                    return;
                }

                var kept = this.rows[sourceId];

                if (TextForm.Stored(kept.Number) != TextForm.Stored(row.Number))
                {
                    throw Refused(
                        row, $"is {row.Number}, but has the identifier {sourceId} of {kept.Number} on row {kept.RowNumber}");
                }

                this.RowsMerged++;

                if (Differences(kept, row) is { Count: > 0 } differences)
                {
                    this.Differing.Add(new DifferingDuplicate(
                        this.Designation.ToString(), sourceId, Place(kept), Place(row), differences));
                }
            }

            /// <summary>The numbers and clauses a reference can point to.</summary>
            /// <returns>The index.</returns>
            public StandardIndex Index() => new(
                this.Designation,
                this.Status,
                this.rows.Values.Select(row => TextForm.Stored(row.Number)).Where(number => number.Length > 0));

            /// <summary>Makes the records.</summary>
            /// <param name="references">Finds what a text points to.</param>
            /// <returns>The records, in the order of the workbook.</returns>
            public IReadOnlyList<RequirementRecord> Records(EcssReferenceFinder references)
            {
                var shared = this.rows.Values
                    .CountBy(row => TextForm.Stored(row.Number))
                    .Where(count => count.Value > 1 && count.Key.Length > 0)
                    .Select(count => count.Key)
                    .ToHashSet(StringComparer.Ordinal);
                var differing = this.Differing.Select(duplicate => duplicate.SourceId).ToHashSet(StringComparer.Ordinal);

                return
                [
                    .. this.rows.Select(entry => this.Record(
                        entry.Key,
                        entry.Value,
                        differing.Contains(entry.Key),
                        shared.Contains(TextForm.Stored(entry.Value.Number)),
                        references)),
                ];
            }

            /// <summary>What a merged row says differently, white space and the like aside.</summary>
            /// <param name="kept">The row that is kept.</param>
            /// <param name="merged">The row that is merged.</param>
            /// <returns>The names of what differs.</returns>
            private static List<string> Differences(EarmRow kept, EarmRow merged)
            {
                static bool Same(string? one, string? other) =>
                    TextForm.Comparison(one ?? string.Empty) == TextForm.Comparison(other ?? string.Empty);

                List<string> differences = [];

                if (Kind(kept) != Kind(merged))
                {
                    differences.Add("type");
                }

                if (Change(kept) != Change(merged))
                {
                    differences.Add("change");
                }

                if (!Same(kept.Text, merged.Text))
                {
                    differences.Add("text");
                }

                if (!Same(kept.Notes, merged.Notes))
                {
                    differences.Add("notes");
                }

                return differences;
            }

            /// <summary>Says where a row is.</summary>
            /// <param name="row">The row.</param>
            /// <returns>The sheet and the number.</returns>
            private static string Place(EarmRow row) => $"{row.Sheet}, row {row.RowNumber}";

            /// <summary>Makes one record.</summary>
            /// <param name="sourceId">The identifier.</param>
            /// <param name="row">The row.</param>
            /// <param name="differing">Whether a merged row differs from it.</param>
            /// <param name="shared">Whether another record has the same number.</param>
            /// <param name="references">Finds what a text points to.</param>
            /// <returns>The record.</returns>
            private RequirementRecord Record(
                string sourceId, EarmRow row, bool differing, bool shared, EcssReferenceFinder references)
            {
                var text = TextForm.Stored(row.Text);
                var number = TextForm.Stored(row.Number) is { Length: > 0 } given ? given : null;
                var notes = Notes(row.Notes);
                var change = Change(row);
                var kind = Kind(row);

                // The text decides. A row marked as deleted that still has its text may be a mistake in the
                // source, so it stays in the checklist, flagged, rather than disappear from it.
                var deleted = IsPlaceholder(text) || (text.Length == 0 && change == RequirementChange.Deleted);

                (RequirementFlag Flag, bool Applies)[] flags =
                [
                    (RequirementFlag.DifferingDuplicate, differing),
                    (RequirementFlag.MarkedDeleted, change == RequirementChange.Deleted && !deleted),
                    (RequirementFlag.NoNumber, number is null),
                    (RequirementFlag.NoText, text.Length == 0),
                    (RequirementFlag.SharedNumber, shared),
                ];

                return new RequirementRecord
                {
                    Standard = this.Designation.Standard,
                    Issue = this.Designation.Issue,
                    Revision = this.Designation.Revision,
                    Corrigendum = this.Designation.Corrigendum,
                    Number = number,
                    SourceId = sourceId,
                    Kind = deleted ? RequirementKind.Deleted : kind,
                    Text = text,
                    TextHash = TextForm.Hash(text),
                    Clause = RequirementNumber.ClauseOf(number),
                    Status = this.Status,
                    Change = change,
                    Flags = [.. flags.Where(flag => flag.Applies).Select(flag => flag.Flag)],
                    SymbolDifferences = [],
                    Notes = notes,
                    References = references.Find(this.Designation, [text, .. notes]),
                };
            }
        }
    }
}
