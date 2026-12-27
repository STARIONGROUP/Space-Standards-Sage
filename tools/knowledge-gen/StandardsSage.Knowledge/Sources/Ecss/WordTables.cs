// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Finds the tables and figures of a standard in its Word files: which caption belongs to which table, their numbers, and
    /// the requirements that refer to them.
    /// </summary>
    public static partial class WordTables
    {
        /// <summary>How many paragraphs can stand between a caption and its table.</summary>
        private const int Distance = 2;

        /// <summary>Finds the tables and figures of a standard.</summary>
        /// <param name="document">Its requirements.</param>
        /// <param name="word">What its Word files hold.</param>
        /// <returns>The tables and figures.</returns>
        public static TablesDocument Of(RequirementsDocument document, WordDocuments word)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(word);

            var files = Enumerable.Range(0, word.Starts.Count - 1).ToList();
            var found = files.Where(file => word.Starts[file] < word.AnnexStart).SelectMany(file => OfFile(word, file)).ToList();

            // An annex in a file of its own is mostly a copy, for people to fill in.
            found.AddRange(files.Where(file => word.Starts[file] >= word.AnnexStart)
                .SelectMany(file => OfFile(word, file))
                .Where(table => !found.Exists(earlier => IsCopy(table, earlier)))
                .ToList());
            found.RemoveAll(table => IsReplaced(table, found));

            var references = document.Requirements
                .Where(requirement => requirement.Kind != RequirementKind.Deleted)
                .SelectMany(TableReferenceFinder.Find)
                .ToList();
            var referring = references
                .Where(reference => reference.Document is null)
                .ToLookup(reference => (reference.Kind, reference.Number), reference => reference.Requirement);
            var numbers = found.Select(table => (table.Kind, table.Number)).ToHashSet();

            return new TablesDocument
            {
                SchemaVersion = TablesDocument.CurrentSchemaVersion,
                Edition = document.Edition,
                Designation = document.Designation,
                Tables =
                [
                    .. found.Select((table, index) => table with
                    {
                        Position = index + 1,
                        ReferredBy = table.Number is { } number ? [.. referring[(table.Kind, number)]] : [],
                    }),
                ],
                NotFound = [.. references.Where(reference => reference.Document is not null || !numbers.Contains((reference.Kind, reference.Number)))],
            };
        }

        /// <summary>Whether a table or figure is a copy of another one.</summary>
        /// <param name="table">The table.</param>
        /// <param name="earlier">The other one.</param>
        /// <returns><c>true</c> when it has the same caption or, without one, the same rows.</returns>
        private static bool IsCopy(TableRecord table, TableRecord earlier) =>
            table.Kind == earlier.Kind
            && table.Caption == earlier.Caption
            && (table.Caption is not null
                || table.Rows.SelectMany(row => row.Cells).SequenceEqual(earlier.Rows.SelectMany(row => row.Cells)));

        /// <summary>Whether what is left of a deleted table has a number that another table has now.</summary>
        /// <param name="table">The table.</param>
        /// <param name="all">All of them.</param>
        /// <returns><c>true</c> when it has.</returns>
        private static bool IsReplaced(TableRecord table, List<TableRecord> all) =>
            table is { Number: not null, Caption: { } caption }
            && caption.StartsWith("<<deleted", StringComparison.OrdinalIgnoreCase)
            && all.Exists(other => other != table && other.Kind == table.Kind && other.Number == table.Number);

        /// <summary>Finds the tables and figures of one file.</summary>
        /// <param name="word">What its Word files hold.</param>
        /// <param name="file">The place of the file.</param>
        /// <returns>The tables and figures in the order of the file, without what refers to them.</returns>
        private static List<TableRecord> OfFile(WordDocuments word, int file)
        {
            var (start, end) = (word.Starts[file], word.Starts[file + 1]);
            var isAnnex = start >= word.AnnexStart;
            var matches = word.Matches
                .Where(match => match.Paragraph >= start && match.Paragraph < end)
                .Select(match => match with { Paragraph = match.Paragraph - start })
                .ToList();
            var paragraphs = word.Paragraphs.Skip(start).Take(end - start).ToList();

            // Word counts the headings of each file on its own, so in a file with one annex only its requirements tell which.
            var clauses = WordTitles.Clauses(paragraphs, matches)
                .Select(clause => isAnnex && !clause.IsConfirmed ? clause with { Number = null } : clause);
            var tables = word.Tables
                .Where(table => table.Start >= start && table.End <= end)
                .Select(table => table with { Start = table.Start - start, End = table.End - start });

            return new Reading(paragraphs, clauses, matches, isAnnex).Read([.. tables]);
        }

        /// <summary>The headings above a list of changes, words or documents, which can be laid out as a table.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"change log|abbreviat|bibliography|\breferences\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Lists();

        /// <summary>What a frame holds: nothing, something without text, or the number of a formula.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(
            @"\A(?:\s|\[(?:picture|formula|object)\]|(?:equation|eq\.?)?\s*[\[(](?:[A-Z][-.\u2010-\u2013])?[0-9]+(?:[-.\u2010-\u2013][0-9]+)*[a-z]?[\])])*\z",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
        private static partial Regex Framed();

        /// <summary>One pass over a file.</summary>
        private sealed class Reading
        {
            /// <summary>The paragraphs.</summary>
            private readonly List<WordParagraph> paragraphs;

            /// <summary>The numbered headings, by their place.</summary>
            private readonly Dictionary<int, WordClause> clauses;

            /// <summary>The requirements, by their place.</summary>
            private readonly Dictionary<int, RequirementRecord> requirements;

            /// <summary>Whether the file is an annex, whose letter cannot be counted.</summary>
            private readonly bool isAnnex;

            /// <summary>What was found.</summary>
            private readonly List<TableRecord> found = [];

            /// <summary>How many tables and figures of this annex Word has numbered.</summary>
            private readonly Dictionary<TableKind, int> counted = [];

            /// <summary>The clause or annex that is being read.</summary>
            private string? clause;

            /// <summary>How many annexes there were.</summary>
            private int annexes;

            /// <summary>The letter of the annex that is being read; <c>null</c> in the body.</summary>
            private string? annex;

            /// <summary>Whether what is being read belongs to the content, and not to the front matter or a list of words.</summary>
            private bool isContent;

            /// <summary>
            /// The last table without a caption: where it was found, and the place after it. A caption right there can be its
            /// own, as it is for a figure that is drawn as a table.
            /// </summary>
            private (int Index, int End)? bare;

            /// <summary>The caption of a table that is still to come, and its place.</summary>
            private (WordCaption Caption, int Place)? waiting;

            /// <summary>Initializes a new instance of the <see cref="Reading"/> class.</summary>
            /// <param name="paragraphs">The paragraphs.</param>
            /// <param name="clauses">The numbered headings.</param>
            /// <param name="matches">Where the requirements are.</param>
            /// <param name="isAnnex">Whether the file is an annex.</param>
            public Reading(List<WordParagraph> paragraphs, IEnumerable<WordClause> clauses, IEnumerable<WordMatch> matches, bool isAnnex)
            {
                this.isAnnex = isAnnex;
                this.paragraphs = paragraphs;
                this.clauses = clauses.ToDictionary(clause => clause.Place);
                this.requirements = matches.ToDictionary(match => match.Paragraph, match => match.Requirement);
            }

            /// <summary>Reads the file.</summary>
            /// <param name="tables">Its tables.</param>
            /// <returns>The tables and figures.</returns>
            public List<TableRecord> Read(List<WordTable> tables)
            {
                var next = 0;

                for (var place = 0; place <= this.paragraphs.Count; place++)
                {
                    for (; next < tables.Count && tables[next].Start == place; next++)
                    {
                        this.Take(tables[next]);
                    }

                    if (place < this.paragraphs.Count)
                    {
                        this.Take(place);
                    }
                }

                this.DropWaiting();

                return this.found;
            }

            /// <summary>Whether a table has nothing to tell without a caption.</summary>
            /// <param name="table">The table.</param>
            /// <returns><c>true</c> when it is empty, or a frame around something else, such as a formula and its number.</returns>
            private static bool IsFrame(WordTable table)
            {
                var cells = table.Rows.SelectMany(row => row.Cells).ToList();

                return cells.Count < 2 || cells.TrueForAll(cell => Framed().IsMatch(cell.Text));
            }

            /// <summary>Reads a paragraph.</summary>
            /// <param name="place">Its place.</param>
            private void Take(int place)
            {
                var paragraph = this.paragraphs[place];

                if (!paragraph.IsInTable && (WordHeading.Of(paragraph.Style) is not null || paragraph.Style == "heading0"))
                {
                    this.TakeHeading(place, paragraph);
                }
                else if (WordCaption.Of(paragraph) is { } caption && (caption.Text.Length > 0 || caption.Number is not null))
                {
                    this.TakeCaption(place, paragraph, this.Numbered(caption));
                }
            }

            /// <summary>Reads a heading.</summary>
            /// <param name="place">Its place.</param>
            /// <param name="paragraph">The paragraph.</param>
            private void TakeHeading(int place, WordParagraph paragraph)
            {
                // A caption belongs to the clause it is in, also when its table did not come.
                this.DropWaiting();

                this.clause = this.clauses.GetValueOrDefault(place)?.Number;
                this.isContent = !Lists().IsMatch(paragraph.Text);

                if (WordHeading.Of(paragraph.Style) is { IsAnnex: true, Level: 1 })
                {
                    this.annexes++;
                    this.annex = this.clause ?? (this.isAnnex ? null : ((char)('A' + this.annexes - 1)).ToString());
                    this.counted.Clear();
                }
            }

            /// <summary>Gives a caption the number that Word shows with it.</summary>
            /// <param name="caption">The caption.</param>
            /// <returns>The caption, with a number when Word makes one.</returns>
            private WordCaption Numbered(WordCaption caption)
            {
                if (!caption.IsCounted || this.annex is null)
                {
                    return caption;
                }

                var count = this.counted[caption.Kind] = this.counted.GetValueOrDefault(caption.Kind) + 1;

                return caption with { Number = string.Create(CultureInfo.InvariantCulture, $"{this.annex}-{count}") };
            }

            /// <summary>Reads a caption. That of a figure is below it, and that of a table above it.</summary>
            /// <param name="place">Its place.</param>
            /// <param name="paragraph">The paragraph.</param>
            /// <param name="caption">The caption.</param>
            private void TakeCaption(int place, WordParagraph paragraph, WordCaption caption)
            {
                if (caption.Kind == TableKind.Figure)
                {
                    this.DropWaiting();
                    this.TakeWithoutTable(place, caption, false);
                }
                else if (paragraph.IsInTable && this.bare is { } around)
                {
                    // The caption is in the table itself.
                    this.TakeWithoutTable(around.End, caption, false);
                }
                else
                {
                    this.DropWaiting();
                    this.waiting = (caption, place);
                }
            }

            /// <summary>Gives a table that was found its caption.</summary>
            /// <param name="table">The table.</param>
            /// <param name="caption">The caption.</param>
            /// <returns>The table with it.</returns>
            private static TableRecord Captioned(TableRecord table, WordCaption caption) => table with
            {
                Kind = caption.Kind,
                Number = caption.Number,
                Caption = caption.Text.Length > 0 ? caption.Text : null,
                Follows = caption.Number is null ? table.Follows : null,
            };

            /// <summary>
            /// Takes a caption that no table comes after: that of the table right before it, or of something that is no text.
            /// </summary>
            /// <param name="place">Its place.</param>
            /// <param name="caption">The caption.</param>
            /// <param name="isIncomplete">Whether there should have been a table.</param>
            private void TakeWithoutTable(int place, WordCaption caption, bool isIncomplete)
            {
                var earlier = this.found.FindIndex(table => IsSame(table, caption));

                if (this.bare is { } before && before.End == place)
                {
                    this.bare = null;

                    if (earlier < 0)
                    {
                        this.found[before.Index] = Captioned(this.found[before.Index], caption);
                    }
                    else
                    {
                        var table = this.found[before.Index];
                        this.found.RemoveAt(before.Index);
                        this.GoOn(earlier, table.Rows, table.IsIncomplete);
                    }
                }
                else if (earlier < 0)
                {
                    this.Add(caption, [], isIncomplete, null);
                }
            }

            /// <summary>Reads a table.</summary>
            /// <param name="table">The table.</param>
            private void Take(WordTable table)
            {
                if (table.Rows.All(row => row.Cells.All(cell => cell.Text.Length == 0)))
                {
                    return;
                }

                if (this.waiting is { } far && table.Start - far.Place - 1 > Distance)
                {
                    this.DropWaiting();
                }

                // A caption in this table is not that of the one before it.
                this.bare = null;

                if (this.waiting is { } above)
                {
                    this.waiting = null;

                    var index = this.found.FindIndex(earlier => IsSame(earlier, above.Caption));

                    if (index < 0)
                    {
                        this.Add(above.Caption, table.Rows, table.IsIncomplete, null);
                    }
                    else
                    {
                        this.GoOn(index, table.Rows, table.IsIncomplete);
                    }

                    return;
                }

                if (this.isContent && !IsFrame(table))
                {
                    this.Add(null, table.Rows, table.IsIncomplete, this.requirements.GetValueOrDefault(table.Start - 1)?.SourceId);
                    this.bare = table.IsBeforePicture ? null : (this.found.Count - 1, table.End);
                }
            }

            /// <summary>Whether a caption goes on with a table or figure that was found.</summary>
            /// <param name="earlier">The one that was found.</param>
            /// <param name="caption">The caption.</param>
            /// <returns><c>true</c> when it has the same number, and says so or has the same text.</returns>
            private static bool IsSame(TableRecord earlier, WordCaption caption) =>
                caption.Number is not null
                && earlier.Number == caption.Number
                && earlier.Kind == caption.Kind
                && (caption.IsContinued || (earlier.Caption ?? string.Empty) == caption.Text);

            /// <summary>Adds the rows of a table that goes on. Its headings are there already.</summary>
            /// <param name="index">The place of the table that was found.</param>
            /// <param name="rows">The rest of its rows.</param>
            /// <param name="isIncomplete">Whether a part of them could not be read.</param>
            private void GoOn(int index, IReadOnlyList<TableRowRecord> rows, bool isIncomplete)
            {
                var earlier = this.found[index];
                var repeated = earlier.Rows.Zip(rows).TakeWhile(pair => IsEqual(pair.First, pair.Second)).Count();

                this.found[index] = earlier with
                {
                    Rows = [.. earlier.Rows, .. rows.Skip(repeated)],
                    IsIncomplete = earlier.IsIncomplete || isIncomplete,
                };
            }

            /// <summary>Whether two rows have the same cells.</summary>
            /// <param name="one">A row.</param>
            /// <param name="other">Another row.</param>
            /// <returns><c>true</c> when they do.</returns>
            private static bool IsEqual(TableRowRecord one, TableRowRecord other) => one.Cells.SequenceEqual(other.Cells);

            /// <summary>Keeps a caption whose table did not come. It can be a picture.</summary>
            private void DropWaiting()
            {
                if (this.waiting is { } above)
                {
                    this.waiting = null;
                    this.TakeWithoutTable(above.Place, above.Caption, true);
                }
            }

            /// <summary>Adds a table or figure.</summary>
            /// <param name="caption">Its caption, if it has one.</param>
            /// <param name="rows">Its rows.</param>
            /// <param name="isIncomplete">Whether a part could not be read.</param>
            /// <param name="follows">The requirement it stands right after, if there is one.</param>
            private void Add(WordCaption? caption, IReadOnlyList<TableRowRecord> rows, bool isIncomplete, string? follows) =>
                this.found.Add(new TableRecord
                {
                    Position = 0,
                    Kind = caption?.Kind ?? TableKind.Table,
                    Number = caption?.Number,
                    Caption = caption is { Text.Length: > 0 } ? caption.Text : null,
                    Clause = this.clause,
                    Rows = rows,
                    IsIncomplete = isIncomplete,
                    Follows = follows,
                    ReferredBy = [],
                });
        }
    }
}
