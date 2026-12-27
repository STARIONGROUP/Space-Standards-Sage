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
    /// Reads the definitions of a standard from its Word file. ECSS gives every term a style of its own, <c>Definition 1</c>
    /// to <c>Definition 3</c> for terms below each other, and what follows it up to the next term or heading is the
    /// definition.
    /// </summary>
    public static partial class WordDefinitions
    {
        /// <summary>What the key of the style of a term starts with. Its level follows.</summary>
        private const string TermStyle = "definition";

        /// <summary>What the key of the style of a note starts with.</summary>
        private const string NoteStyle = "note";

        /// <summary>The mark for a table, whose cells would make no sense as text.</summary>
        private const string TableMark = "[table]";

        /// <summary>The styles that start a note. Any other goes on with the one before it.</summary>
        private static readonly string[] NewNotes = ["note", "notenumbered", "noteblack"];

        /// <summary>The styles of ordinary text, which belongs to the definition also when it comes after a note.</summary>
        private static readonly string[] Plain = ["paragraph", "normal", ""];

        /// <summary>What stands for something that could not be read.</summary>
        private static readonly string[] Marks = [TableMark, "[picture]", "[formula]", "[object]", SymbolFont.Unknown];

        /// <summary>Finds the definitions of a standard.</summary>
        /// <param name="document">Its requirements.</param>
        /// <param name="word">What its Word files hold. An annex in a file of its own defines nothing.</param>
        /// <returns>The definitions.</returns>
        public static DefinitionsDocument Of(RequirementsDocument document, WordDocuments word)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(word);

            var paragraphs = word.Paragraphs.Take(word.AnnexStart).ToList();
            var clauses = WordTitles.Clauses(paragraphs, [.. word.Matches.Where(match => match.Paragraph < paragraphs.Count)]);
            var reading = new Reading(clauses);

            for (var place = 0; place < paragraphs.Count; place++)
            {
                reading.Take(place, paragraphs[place]);
            }

            return new DefinitionsDocument
            {
                SchemaVersion = DefinitionsDocument.CurrentSchemaVersion,
                Edition = document.Edition,
                Designation = document.Designation,
                TermsFrom = TermsFrom(paragraphs, StandardDesignation.Parse(document.Designation).Standard),
                Definitions = [.. WithoutCopies(reading.Found).Select((term, index) => term.ToRecord(index + 1))],
            };
        }

        /// <summary>
        /// Leaves out what only repeats another definition of the standard: the glossary has some terms twice, the second time
        /// without a number, filled in by cross-references.
        /// </summary>
        /// <param name="found">What was found.</param>
        /// <returns>The definitions that have a text and are no copy.</returns>
        private static IEnumerable<Term> WithoutCopies(List<Term> found)
        {
            var numbered = found.Where(term => term.HasNumber).Select(term => term.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            return found.Where(term => term.HasText && (term.HasNumber || !numbered.Contains(term.Name)));
        }

        /// <summary>Finds the standards whose terms apply too. The clause on terms names them.</summary>
        /// <param name="paragraphs">The paragraphs of the standard.</param>
        /// <param name="own">The standard itself, without its issue.</param>
        /// <returns>The standards without their issue, each once.</returns>
        private static List<string> TermsFrom(List<WordParagraph> paragraphs, string own)
        {
            var found = new List<string>();
            var isOnTerms = false;

            foreach (var paragraph in paragraphs)
            {
                if (WordHeading.IsHeading(paragraph.Style) || LevelOf(paragraph.Style) is not null)
                {
                    isOnTerms = WordHeading.IsHeading(paragraph.Style) && OnTerms().IsMatch(paragraph.Text);
                }
                else if (isOnTerms && !paragraph.IsInTable && Applying().IsMatch(paragraph.Text))
                {
                    found.AddRange(Standards().Matches(TextForm.Comparison(paragraph.Text)).Select(match => EcssGlossary.Corrected(match.Value)));
                }
            }

            return [.. found.Where(standard => standard != own).Distinct(StringComparer.Ordinal)];
        }

        /// <summary>Gives the level of a term.</summary>
        /// <param name="style">The key of the style of a paragraph.</param>
        /// <returns>The level, from 1; <c>null</c> when the paragraph is no term.</returns>
        private static int? LevelOf(string style) =>
            style.Length == TermStyle.Length + 1 && style.StartsWith(TermStyle, StringComparison.Ordinal) && style[^1] is >= '1' and <= '9'
                ? style[^1] - '0'
                : null;

        /// <summary>The heading above the terms, and not the one above the abbreviated terms.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A(?!abbreviat).*\bterms\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline)]
        private static partial Regex OnTerms();

        /// <summary>The sentence that says that terms, or definitions, of another standard apply.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\b(?:term|definition)s?\b.*\bappl(?:y|ies)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline)]
        private static partial Regex Applying();

        /// <summary>A standard, without its issue. One spelling of the glossary leaves out its branch.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\bECSS-(?:[A-Z]-)?(?:ST|AS)-[0-9]+(?:-[0-9]+)*", RegexOptions.CultureInvariant)]
        private static partial Regex Standards();

        /// <summary>The number in front of a term that was typed, and not made by Word.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A[0-9]+(?:\.[0-9]+)+\s+", RegexOptions.CultureInvariant)]
        private static partial Regex Typed();

        /// <summary>The document a definition was taken from.</summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"\A\[[^\[\]]+\]\z", RegexOptions.CultureInvariant)]
        private static partial Regex Origin();

        /// <summary>One pass over a standard.</summary>
        private sealed class Reading
        {
            /// <summary>How many levels of headings are above the terms. Word counts those of a lower level with the terms.</summary>
            private const int UpperLevels = 2;

            /// <summary>The numbered headings, by their place.</summary>
            private readonly Dictionary<int, WordClause> clauses;

            /// <summary>
            /// The number that is being counted: the level of each part, how far it has got, and the term when it is one.
            /// </summary>
            private readonly Stack<(int Level, int Count, string? Term)> parts = [];

            /// <summary>The number of the clause; <c>null</c> when it is not certain.</summary>
            private string? clause;

            /// <summary>The term whose definition is being read.</summary>
            private Term? current;

            /// <summary>Whether the front matter is over.</summary>
            private bool isContent;

            /// <summary>Initializes a new instance of the <see cref="Reading"/> class.</summary>
            /// <param name="clauses">The numbered headings.</param>
            public Reading(IEnumerable<WordClause> clauses)
            {
                this.clauses = clauses.ToDictionary(clause => clause.Place);
            }

            /// <summary>Gets the terms that were found, also those that are only a heading or a copy.</summary>
            public List<Term> Found { get; } = [];

            /// <summary>Reads a paragraph.</summary>
            /// <param name="place">Its place.</param>
            /// <param name="paragraph">The paragraph.</param>
            public void Take(int place, WordParagraph paragraph)
            {
                if (WordHeading.IsHeading(paragraph.Style))
                {
                    this.current = null;
                    this.TakeHeading(place, WordHeading.Of(paragraph.Style));
                }
                else if (this.isContent && LevelOf(paragraph.Style) is { } level)
                {
                    this.TakeTerm(paragraph, level + UpperLevels);
                }
                else
                {
                    this.current?.Add(paragraph);
                }
            }

            /// <summary>Reads a heading.</summary>
            /// <param name="place">Its place.</param>
            /// <param name="heading">The heading; <c>null</c> for one without a number.</param>
            private void TakeHeading(int place, WordHeading? heading)
            {
                if (heading is not { } kind)
                {
                    return;
                }

                this.isContent = true;

                if (kind.Level > UpperLevels)
                {
                    this.Count(kind.Level, null);

                    return;
                }

                this.parts.Clear();
                this.clause = this.clauses.GetValueOrDefault(place)?.Number;
            }

            /// <summary>Reads a term.</summary>
            /// <param name="paragraph">The paragraph.</param>
            /// <param name="level">Its level, counted with the headings.</param>
            private void TakeTerm(WordParagraph paragraph, int level)
            {
                var name = Typed().Replace((paragraph.Written ?? paragraph.Text).ReplaceLineEndings(" "), string.Empty).Trim();

                var isPlaceholder = EarmNormalizer.IsPlaceholder(name);

                if (!paragraph.IsUnnumbered)
                {
                    this.Count(level, isPlaceholder ? null : name);
                }

                if (isPlaceholder)
                {
                    this.current = null;

                    return;
                }

                this.current = new Term(
                    name,
                    !paragraph.IsUnnumbered,
                    paragraph.IsUnnumbered ? null : this.Number(),
                    paragraph.IsUnnumbered ? null : this.parts.Skip(1).Select(part => part.Term).FirstOrDefault(term => term is not null));
                this.current.AddBelow(paragraph);
                this.Found.Add(this.current);
            }

            /// <summary>Counts a heading or a term, below the last one of a higher level.</summary>
            /// <param name="level">Its level.</param>
            /// <param name="term">The term, if it is one.</param>
            private void Count(int level, string? term)
            {
                while (this.parts.TryPeek(out var lower) && lower.Level > level)
                {
                    this.parts.Pop();
                }

                var count = this.parts.TryPeek(out var same) && same.Level == level ? this.parts.Pop().Count : 0;
                this.parts.Push((level, count + 1, term));
            }

            /// <summary>Gives the number that has been reached.</summary>
            /// <returns>The number, or <c>null</c> when that of the clause is not certain.</returns>
            private string? Number() => this.clause is null
                ? null
                : string.Join('.', this.parts.Reverse().Select(part => part.Count.ToString(CultureInfo.InvariantCulture)).Prepend(this.clause));
        }

        /// <summary>A term while its definition is read.</summary>
        private sealed class Term
        {
            /// <summary>The number of the term.</summary>
            private readonly string? number;

            /// <summary>What it is listed under.</summary>
            private readonly string? group;

            /// <summary>The paragraphs of the definition.</summary>
            private readonly List<string> text = [];

            /// <summary>The notes.</summary>
            private readonly List<string> notes = [];

            /// <summary>The document it was taken from.</summary>
            private string? source;

            /// <summary>Whether the last paragraph was in a table.</summary>
            private bool isInTable;

            /// <summary>Initializes a new instance of the <see cref="Term"/> class.</summary>
            /// <param name="name">The term.</param>
            /// <param name="hasNumber">Whether Word numbers it.</param>
            /// <param name="number">The number, when it is certain.</param>
            /// <param name="group">What it is listed under.</param>
            public Term(string name, bool hasNumber, string? number, string? group)
            {
                this.Name = name;
                this.HasNumber = hasNumber;
                this.number = number;
                this.group = group;
            }

            /// <summary>Gets the term.</summary>
            public string Name { get; }

            /// <summary>Gets a value indicating whether Word numbers it, also when the number is not certain.</summary>
            public bool HasNumber { get; }

            /// <summary>Gets a value indicating whether there is a definition. Without one, it is a heading above other terms.</summary>
            public bool HasText => this.text.Count > 0 || this.notes.Count > 0;

            /// <summary>Adds a paragraph to the definition.</summary>
            /// <param name="paragraph">The paragraph.</param>
            public void Add(WordParagraph paragraph)
            {
                this.AddLine(paragraph);
                this.AddBelow(paragraph);
            }

            /// <summary>Adds what stands below a paragraph and has no text, such as a formula.</summary>
            /// <param name="paragraph">The paragraph.</param>
            public void AddBelow(WordParagraph paragraph)
            {
                if (paragraph.Below is not { } below)
                {
                    return;
                }

                if (this.notes.Count > 0)
                {
                    this.notes[^1] += $"\n{below}";
                }
                else
                {
                    this.text.Add(below);
                }
            }

            /// <summary>Makes the record.</summary>
            /// <param name="position">Its place among the definitions.</param>
            /// <returns>The record.</returns>
            public DefinitionRecord ToRecord(int position) => new()
            {
                Position = position,
                Term = this.Name,
                Number = this.number,
                Group = this.group,
                Text = string.Join('\n', this.text),
                Notes = this.notes,
                Source = this.source,
                IsIncomplete = this.text.Concat(this.notes).Append(this.Name).Any(each => Array.Exists(Marks, mark => each.Contains(mark, StringComparison.Ordinal))),
            };

            /// <summary>Adds a paragraph to the text, to the notes, or as the source.</summary>
            /// <param name="paragraph">The paragraph.</param>
            private void AddLine(WordParagraph paragraph)
            {
                var line = paragraph.IsInTable ? TableMark : paragraph.Written ?? paragraph.Text;
                var isSameTable = paragraph.IsInTable && this.isInTable;
                this.isInTable = paragraph.IsInTable;

                if (isSameTable)
                {
                    return;
                }

                var isPlain = !paragraph.IsInTable && Plain.Contains(paragraph.Style);

                if (isPlain && this.source is null && Origin().IsMatch(line) && !Marks.Contains(line))
                {
                    this.source = line;
                }
                else if (!paragraph.IsInTable && (NewNotes.Contains(paragraph.Style)
                    || (this.notes.Count == 0 && paragraph.Style.StartsWith(NoteStyle, StringComparison.Ordinal))))
                {
                    this.notes.Add(line);
                }
                else if (isPlain || this.notes.Count == 0)
                {
                    this.text.Add(line);
                }
                else
                {
                    this.notes[^1] += $"\n{line}";
                }
            }
        }
    }
}
