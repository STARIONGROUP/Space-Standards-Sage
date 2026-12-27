// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;

    /// <content>
    /// Definitions.
    /// </content>
    public sealed partial class SageQuery
    {
        /// <summary>What a message about them starts with.</summary>
        private const string TheDefinitions = "The definitions";

        /// <summary>Gives what the standards mean by a term.</summary>
        /// <param name="term">
        /// The term, or its abbreviation. A term with the same name answers, or else one that differs only in the form of its words.
        /// </param>
        /// <param name="standard">
        /// The standard whose meaning counts, with or without its issue and revision; <c>null</c> for every active standard.
        /// When it does not define the term itself, the standards answer whose terms it says apply to it.
        /// </param>
        /// <param name="issue">The issue, such as <c>C</c>; <c>null</c> to leave it open.</param>
        /// <param name="revision">The revision, 0 for none; <c>null</c> to leave it open.</param>
        /// <param name="edition">The edition; <c>null</c> for the default one.</param>
        /// <returns>
        /// The definitions. It is unavailable when no Word file was read that can have it, and a miss when the term is not
        /// defined.
        /// </returns>
        /// <exception cref="ArgumentException"><paramref name="term"/> is blank.</exception>
        /// <exception cref="KnowledgeUnreadableException">The knowledge of the edition cannot be read.</exception>
        public QueryResult<DefinitionsAnswer> Definition(
            string term, string? standard = null, string? issue = null, int? revision = null, string? edition = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(term);

            if (!string.IsNullOrWhiteSpace(standard))
            {
                return this.InStandard(standard, issue, revision, edition, located => this.DefinitionFor(located, term.Trim()));
            }

            if (!TryEdition(this.Manifest(), edition, null, out var id, out var miss))
            {
                return QueryResult<DefinitionsAnswer>.Missed(miss, null);
            }

            var source = this.SourceOf(id);
            var known = this.DefinitionsOfActive(source, id);

            if (known.Count == 0)
            {
                return QueryResult<DefinitionsAnswer>.NotGenerated(this.NoDefinitions(source, id));
            }

            var found = Find(known, term);
            var warnings = this.WithoutGlossary(source, id, known).ToList();

            return found.Count > 0
                ? this.Answer(id, found, warnings)
                : QueryResult<DefinitionsAnswer>.Missed(
                    new Miss(
                        MissReason.Term,
                        string.Join(' ', warnings.Prepend($"No active standard defines '{term.Trim()}'. Standards with a Word file that were asked: {known.Count}.")),
                        NearMatches.Terms(TermsOf(known), term)),
                    this.Ground(GroundingTier.Derived, id, this.StandardsFolder(id)));
        }

        /// <summary>Finds a term in what several standards define.</summary>
        /// <param name="defining">The standards with their definitions.</param>
        /// <param name="term">The term.</param>
        /// <returns>The definitions of it, in the order of the standards.</returns>
        private static IReadOnlyList<Defined> Find(IEnumerable<Defining> defining, string term) => DefinedTerm.Find(
            [.. defining.SelectMany(each => each.Document.Definitions.Select(record => new Defined(each, record)))], each => each.Record.Term, term);

        /// <summary>Gives the terms that standards define.</summary>
        /// <param name="defining">The standards with their definitions.</param>
        /// <returns>The terms, as they are printed.</returns>
        private static IEnumerable<string> TermsOf(IEnumerable<Defining> defining) =>
            defining.SelectMany(each => each.Document.Definitions).Select(record => record.Term);

        /// <summary>
        /// Says why no active standard has definitions, and what to do. The Word file of a superseded standard does not count:
        /// it can be read, but it is only asked for by its name.
        /// </summary>
        /// <param name="source">The source of the body.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The message.</returns>
        private string NoDefinitions(IStandardsSource source, EditionId edition)
        {
            var active = this.StandardsOf(edition).Standards
                .Where(standard => standard.Status == StandardStatus.Active)
                .Select(standard => standard.Designation)
                .ToHashSet(StringComparer.Ordinal);

            // The glossary is not among the standards before something was generated from it.
            return HasWordFile(this.layout.Word(edition), standard => standard.Standard == source.Glossary || active.Contains(standard.ToString()))
                ? $"No definitions are known in edition {edition}, although Word files of it are imported. {GenerateIt}"
                : $"No definitions are known in edition {edition}, because no Word file of an active standard was read. Import them with "
                    + "'standards-sage import-word', or read the standards themselves.";
        }

        /// <summary>Warns that the glossary is not there, which defines most of the common terms.</summary>
        /// <param name="source">The source of the body.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="known">The standards whose definitions are known.</param>
        /// <returns>The warning, if there is one.</returns>
        private IEnumerable<string> WithoutGlossary(IStandardsSource source, EditionId edition, List<Defining> known)
        {
            if (source.Glossary is { } glossary && !known.Exists(each => each.Located.Standard.Standard == glossary))
            {
                yield return HasWordFile(this.layout.Word(edition), standard => standard.Standard == glossary)
                    ? $"The glossary {glossary} is imported, but nothing was generated from it. It defines the terms that most standards use. {GenerateIt}"
                    : $"The glossary {glossary} is not imported. It defines the terms that most standards use. Import its Word file "
                        + "with 'standards-sage import-word'.";
            }
        }

        /// <summary>The address of a definition: by its term, when that names it and not another one.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="record">The definition.</param>
        /// <param name="all">The definitions of the standard.</param>
        /// <returns>The address.</returns>
        private static string AddressOf(
            EditionId edition, StandardDesignation standard, DefinitionRecord record, IReadOnlyList<DefinitionRecord> all) =>
            SageAddress.Definition(
                edition,
                standard,
                all.First(other => DefinedTerm.Key(other.Term) == DefinedTerm.Key(record.Term)).Position == record.Position
                    ? record.Term
                    : string.Create(CultureInfo.InvariantCulture, $"{SageAddress.PositionMark}{record.Position}"));

        /// <summary>Finds the definition that an address names: the term as it is printed goes before another form of it.</summary>
        /// <param name="all">The definitions of the standard.</param>
        /// <param name="target">The term, or its position after a mark.</param>
        /// <returns>The definition; <c>null</c> when there is none.</returns>
        private static DefinitionRecord? RecordOf(IReadOnlyList<DefinitionRecord> all, string target)
        {
            if (target.StartsWith(SageAddress.PositionMark))
            {
                return all.FirstOrDefault(each => each.Position.ToString(CultureInfo.InvariantCulture) == target[1..]);
            }

            return all.FirstOrDefault(each => each.Term == target)
                ?? (DefinedTerm.Find(all, each => each.Term, target) is [var first, ..] ? first : null);
        }

        /// <summary>Warns about what is missing from a definition, or can be mistaken.</summary>
        /// <param name="defined">The definition.</param>
        /// <returns>The warnings.</returns>
        private static IEnumerable<string> Irregularities(Defined defined)
        {
            var ((located, document), record) = defined;

            if (record.IsIncomplete)
            {
                yield return "A part of this could not be read. A mark such as [formula], [picture] or [table] stands in its place. Read that "
                    + "part in the standard itself.";
            }

            var key = DefinedTerm.Key(record.Term);
            var sharing = document.Definitions
                .Where(other => other.Position != record.Position && DefinedTerm.Key(other.Term) == key)
                .Select(other => AddressOf(located.Edition, located.Designation, other, document.Definitions))
                .ToList();

            if (sharing.Count > 0)
            {
                yield return $"The standard defines this term more than once. Also: {string.Join(", ", sharing)}.";
            }
        }

        /// <summary>Answers with a definition.</summary>
        /// <param name="defined">The definition.</param>
        /// <returns>The answer.</returns>
        private static DefinitionAnswer Describe(Defined defined)
        {
            var ((located, document), record) = defined;

            return new DefinitionAnswer
            {
                Citation = $"{located.Designation.ToCitation()}, {(record.Number is { } number ? $"definition {number}" : $"definition of {record.Term}")}",
                Address = AddressOf(located.Edition, located.Designation, record, document.Definitions),
                Standard = located.Standard.Designation,
                StandardTitle = located.Standard.Title,
                Status = located.Standard.Status,
                Term = record.Term,
                Number = record.Number,
                Group = record.Group,
                Text = record.Text,
                Notes = record.Notes,
                Source = record.Source,
                Warnings = [.. Supersession(located), .. Irregularities(defined)],
                Copyright = located.Source.Copyright,
            };
        }

        /// <summary>Answers with what a standard means by a term: its own definition, or else that of the standards whose terms apply to it.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="term">The term.</param>
        /// <returns>The answer, or that the term is not defined, or not known.</returns>
        private QueryResult<DefinitionsAnswer> DefinitionFor(Located located, string term)
        {
            if (this.DefinitionsOf(located.Edition, located.Designation) is not { } own)
            {
                return QueryResult<DefinitionsAnswer>.NotGenerated(this.NotKnown(located, TheDefinitions));
            }

            var itself = new Defining(located, own);

            if (Find([itself], term) is { Count: > 0 } defined)
            {
                return this.Answer(located.Edition, defined, []);
            }

            var cited = located.Designation.ToCitation();
            var known = this.DefinitionsOfActive(located.Source, located.Edition);
            var applying = known.Where(each => own.TermsFrom.Contains(each.Located.Standard.Standard)).ToList();
            var unknown = own.TermsFrom.Where(standard => !applying.Exists(each => each.Located.Standard.Standard == standard)).ToList();
            var names = string.Join(", ", applying.Select(each => each.Located.Designation.ToCitation()));
            var gaps = this.Unknown(located.Edition, unknown).ToList();

            if (Find(applying, term) is { Count: > 0 } applied)
            {
                return this.Answer(
                    located.Edition,
                    applied,
                    [$"{cited} does not define this term itself. It says that terms of these standards apply to it: {names}.", .. gaps]);
            }

            var others = Find(known, term).Select(each => each.Defining.Located.Standard.Designation).Distinct().ToList();
            var message = $"{cited} does not define '{term}'"
                + (applying.Count > 0 ? $", and neither do the standards whose terms apply to it: {names}." : ".");

            if (others.Count > 0)
            {
                message += $" Defined for their own subject by: {string.Join(", ", others)}. Ask for the term without a standard to read those.";
            }

            return QueryResult<DefinitionsAnswer>.Missed(
                new Miss(
                    MissReason.Term,
                    string.Join(' ', gaps.Prepend(message)),
                    NearMatches.Terms(TermsOf(applying.Prepend(itself)), term)),
                this.Ground(GroundingTier.Derived, located.Edition, this.layout.Definitions(located.Edition, located.Designation)));
        }

        /// <summary>Says which standards whose terms apply are not known, and what to do.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standards">The standards that are not known, without their issues.</param>
        /// <returns>
        /// A message for those without a Word file, and one for those that have it but that nothing was generated from. The
        /// Word file of a superseded revision does not count, since only the terms of the active one apply.
        /// </returns>
        private IEnumerable<string> Unknown(EditionId edition, IReadOnlyList<string> standards)
        {
            var superseded = this.StandardsOf(edition).Standards
                .Where(standard => standard.Status == StandardStatus.Superseded)
                .Select(standard => standard.Designation)
                .ToHashSet(StringComparer.Ordinal);
            var imported = standards
                .Where(standard => HasWordFile(
                    this.layout.Word(edition), each => each.Standard == standard && !superseded.Contains(each.ToString())))
                .ToList();
            var missing = standards.Except(imported).ToList();

            if (missing.Count > 0)
            {
                yield return $"Terms of these apply to it too, but are not known here: {string.Join(", ", missing)}. Import their Word files "
                    + "with 'standards-sage import-word'.";
            }

            if (imported.Count > 0)
            {
                yield return "Terms of these apply to it too, but are not known here, although a Word file of them is imported: "
                    + $"{string.Join(", ", imported)}. {GenerateIt}";
            }
        }

        /// <summary>Answers with the definition that an address names.</summary>
        /// <param name="located">The standard.</param>
        /// <param name="target">The term, or its position after a mark.</param>
        /// <returns>The answer; the miss; or that no Word file was read.</returns>
        private QueryResult<DefinitionAnswer> Definition(Located located, string target)
        {
            if (this.DefinitionsOf(located.Edition, located.Designation) is not { } document)
            {
                return QueryResult<DefinitionAnswer>.NotGenerated(this.NotKnown(located, TheDefinitions));
            }

            var defining = new Defining(located, document);
            var file = this.layout.Definitions(located.Edition, located.Designation);
            var record = RecordOf(document.Definitions, target);

            return record is null
                ? QueryResult<DefinitionAnswer>.Missed(
                    new Miss(
                        MissReason.Term,
                        $"{located.Designation.ToCitation()} has no definition {target}.",
                        NearMatches.Terms(TermsOf([defining]), target)),
                    this.Ground(GroundingTier.Derived, located.Edition, file))
                : QueryResult<DefinitionAnswer>.Found(
                    Describe(new Defined(defining, record)), this.Ground(GroundingTier.Normative, located.Edition, file));
        }

        /// <summary>Answers with definitions.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="found">The definitions, at least one.</param>
        /// <param name="warnings">What the reader must know about all of them.</param>
        /// <returns>The answer. When they are of several standards, it comes from the folder with those.</returns>
        private QueryResult<DefinitionsAnswer> Answer(EditionId edition, IReadOnlyList<Defined> found, IReadOnlyList<string> warnings)
        {
            var standards = found.Select(each => each.Defining.Located.Designation).Distinct().ToList();

            return QueryResult<DefinitionsAnswer>.Found(
                new DefinitionsAnswer { Definitions = [.. found.Select(Describe)], Warnings = warnings },
                this.Ground(
                    GroundingTier.Normative,
                    edition,
                    standards.Count == 1 ? this.layout.Definitions(edition, standards[0]) : this.StandardsFolder(edition)));
        }

        /// <summary>Gives what the active standards define.</summary>
        /// <param name="source">The source of the body.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The standards of which a Word file was read, the glossary first.</returns>
        private List<Defining> DefinitionsOfActive(IStandardsSource source, EditionId edition)
        {
            var all = this.StandardsOf(edition).Standards;

            return
            [
                .. all.Where(standard => standard.Status == StandardStatus.Active)
                    .OrderBy(standard => standard.Standard != source.Glossary)
                    .Select(standard => new Located(source, edition, all, standard, StandardDesignation.Parse(standard.Designation)))
                    .Select(located => (Located: located, Document: this.DefinitionsOf(edition, located.Designation)))
                    .Where(each => each.Document is not null)
                    .Select(each => new Defining(each.Located, each.Document!)),
            ];
        }

        /// <summary>Reads the definitions of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The document; <c>null</c> when no Word file of the standard was read.</returns>
        private DefinitionsDocument? DefinitionsOf(EditionId edition, StandardDesignation standard) =>
            this.layout.Definitions(edition, standard) is { Exists: true } file
                ? this.documents.Get(file, RecordsJsonContext.Default.DefinitionsDocument, GeneratedFiles.IsCurrent)
                : null;

        /// <summary>Gives the folder with the files of the standards, for an answer that comes from several.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The path.</returns>
        private FileInfo StandardsFolder(EditionId edition) => new(Path.Combine(this.layout.Knowledge(edition).FullName, SageLayout.StandardsFolder));

        /// <summary>Finds the source that reads an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns>The source.</returns>
        /// <exception cref="KnowledgeUnreadableException">There is none in this version.</exception>
        private IStandardsSource SourceOf(EditionId edition) => this.sources.FirstOrDefault(source => source.Body == edition.Body)
            ?? throw new KnowledgeUnreadableException($"This version of Standards Sage cannot read editions of {edition.Body}.");

        /// <summary>A standard with what it defines.</summary>
        /// <param name="Located">The standard.</param>
        /// <param name="Document">Its definitions.</param>
        private sealed record Defining(Located Located, DefinitionsDocument Document);

        /// <summary>A definition with the standard it is in.</summary>
        /// <param name="Defining">The standard.</param>
        /// <param name="Record">The definition.</param>
        private sealed record Defined(Defining Defining, DefinitionRecord Record);
    }
}
