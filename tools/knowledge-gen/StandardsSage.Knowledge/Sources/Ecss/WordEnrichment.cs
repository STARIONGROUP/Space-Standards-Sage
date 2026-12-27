// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Adds what the Word files have and the EARM has not: the titles. It also reports how well the files fit.
    /// </summary>
    public sealed class WordEnrichment
    {
        /// <summary>Reads the files of a standard.</summary>
        private readonly WordFolderReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordEnrichment"/> class.</summary>
        /// <param name="reader">Reads the files of a standard.</param>
        public WordEnrichment(WordFolderReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);

            this.reader = reader;
        }

        /// <summary>Adds what the Word files of an edition have.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="earm">What its EARM has.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>
        /// The same with the titles, and the report. A standard without a Word file that can be read stays as it was.
        /// </returns>
        public (NormalizedEarm Earm, WordReport Report) Enrich(EditionId edition, NormalizedEarm earm, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(edition);
            ArgumentNullException.ThrowIfNull(earm);

            var read = earm.Requirements.AsParallel().AsOrdered().WithCancellation(cancellationToken)
                .WithDegreeOfParallelism(WordFolderReader.Parallelism)
                .Select(document => this.Enrich(edition, document))
                .ToList();
            var titles = read.ToDictionary(each => each.Document.Designation, each => each.Title, StringComparer.Ordinal);
            var reported = read.Select(each => each.Report).OfType<WordStandard>().ToList();
            var standards = earm.Standards.Standards.Select(standard => standard with { Title = titles.GetValueOrDefault(standard.Designation) }).ToList();

            return (
                earm with
                {
                    Requirements = [.. read.Select(each => each.Document)],
                    Standards = earm.Standards with { Standards = standards },
                },
                new WordReport
                {
                    SchemaVersion = WordReport.CurrentSchemaVersion,
                    Edition = edition.ToString(),
                    Standards = reported,
                    Missing =
                    [
                        .. standards.Where(standard => standard.Status == StandardStatus.Active).Select(standard => standard.Designation)
                            .Except(reported.Select(standard => standard.Designation), StringComparer.Ordinal),
                    ],
                });
        }

        /// <summary>Adds the titles to the requirements of a standard.</summary>
        /// <param name="document">The requirements.</param>
        /// <param name="clauses">The titles.</param>
        /// <returns>The same with titles.</returns>
        private static RequirementsDocument WithTitles(RequirementsDocument document, IReadOnlyList<ClauseTitle> clauses)
        {
            var titles = clauses.ToDictionary(clause => clause.Number, clause => clause.Title, StringComparer.Ordinal);

            return document with
            {
                Clauses = clauses,
                Requirements =
                [
                    .. document.Requirements.Select(record =>
                        record with { ClauseTitle = record.Clause is { } clause ? titles.GetValueOrDefault(clause) : null }),
                ],
            };
        }

        /// <summary>Reports how well the Word files of a standard fit its requirements.</summary>
        /// <param name="document">The requirements, with the titles that were found.</param>
        /// <param name="word">What the files hold.</param>
        /// <returns>The report.</returns>
        private static WordStandard Report(RequirementsDocument document, WordDocuments word)
        {
            var (paragraphs, matches) = (word.Paragraphs, word.Matches);
            var places = matches.Select(match => match.Paragraph).ToHashSet();
            var found = matches.Select(match => match.Requirement.SourceId).ToHashSet(StringComparer.Ordinal);
            var live = document.Requirements.Where(requirement => requirement.Kind != RequirementKind.Deleted).ToList();
            var kinds = matches.Where(match => match.Requirement.Kind != RequirementKind.Deleted).ToLookup(match => match.Kind);

            return new WordStandard
            {
                Designation = document.Designation,
                Files = word.Files,
                Requirements = live.Count,
                ByIdentifier = kinds[WordMatchKind.Identifier].Count(),
                ByText = kinds[WordMatchKind.Text].Count(),
                BySimilarText = kinds[WordMatchKind.SimilarText].Count(),
                NotFound = [.. live.Where(requirement => !found.Contains(requirement.SourceId)).Select(requirement => requirement.Number ?? requirement.SourceId)],
                Unknown = Enumerable.Range(0, paragraphs.Count).Count(index =>
                    WordMatcher.IsRequirement(paragraphs[index]) && !places.Contains(index) && !EarmNormalizer.IsPlaceholder(paragraphs[index].Text)),
                WithoutTitle =
                [
                    .. RequirementNumber.ClausesOf(live).Except(document.Clauses.Select(clause => clause.Number), StringComparer.Ordinal),
                ],
                Problem = word.Problem,
            };
        }

        /// <summary>Adds what the Word files of a standard have.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="document">The requirements of the standard.</param>
        /// <returns>Its title, its requirements and the report; without files, only the requirements.</returns>
        private (string? Title, RequirementsDocument Document, WordStandard? Report) Enrich(EditionId edition, RequirementsDocument document)
        {
            if (this.reader.Read(edition, document) is not { } word)
            {
                return (null, document, null);
            }

            // Word counts the headings of each file on its own, so only those of the standard itself can be numbered.
            var own = word.Paragraphs.Take(word.AnnexStart).ToList();
            var titled = word.Problem is null
                ? WithTitles(document, WordTitles.OfClauses(
                    document.Requirements, own, [.. word.Matches.Where(match => match.Paragraph < own.Count)]))
                : document;

            return (WordTitles.OfStandard(own), titled, Report(titled, word));
        }
    }
}
