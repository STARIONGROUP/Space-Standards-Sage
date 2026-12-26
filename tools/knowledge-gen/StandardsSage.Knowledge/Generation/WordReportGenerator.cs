// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Reports how well the Word files fit the requirements. An edition without Word files gets a report too, which
    /// says that every standard misses its file.
    /// </summary>
    public sealed class WordReportGenerator : ISageGenerator
    {
        /// <summary>The name of the artifact.</summary>
        public const string ArtifactName = "word-report";

        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads a Word file.</summary>
        private readonly IWordReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordReportGenerator"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads a Word file.</param>
        public WordReportGenerator(ISageLayout layout, IWordReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.reader = reader;
        }

        /// <summary>Gets what this generator produces: <see cref="ArtifactName"/>.</summary>
        public string Artifact => ArtifactName;

        /// <summary>Gets where this generator sits in a full run: after the requirements, which it reads.</summary>
        public int Order => 15;

        /// <summary>Generates the report of an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>
        /// What was written, or a <see cref="GenerationOutcome.Skipped"/> result when the requirements of the edition are
        /// not generated.
        /// </returns>
        /// <exception cref="GenerationRefusedException">The requirements are there, but cannot be read.</exception>
        public async Task<GenerationResult> GenerateAsync(EditionId edition, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            if (!this.layout.Standards(edition).Exists)
            {
                return GenerationResult.Skipped($"the requirements of {edition} are not generated");
            }

            WordReport report;

            try
            {
                report = this.Report(edition, cancellationToken);
            }
            catch (KnowledgeUnreadableException exception)
            {
                throw new GenerationRefusedException(exception.Message, exception);
            }

            var file = this.layout.WordReport(edition);
            await ReaderSafeFile.WriteAllTextAsync(
                file.FullName, RecordsJsonContext.Render(report, RecordsJsonContext.Readable.WordReport), cancellationToken);

            return GenerationResult.Generated([file]);
        }

        /// <summary>Makes the report.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>The report.</returns>
        private WordReport Report(EditionId edition, CancellationToken cancellationToken)
        {
            var standards = GeneratedFiles.Standards(this.layout, edition).Standards;
            var files = standards
                .Select(standard => (standard.Designation, Files: this.FilesOf(edition, StandardDesignation.Parse(standard.Designation))))
                .Where(each => each.Files.Count > 0)
                .Select(each => (each.Designation, each.Files,
                    GeneratedFiles.Requirements(this.layout, edition, StandardDesignation.Parse(each.Designation)).Requirements))
                .ToList();

            return new WordReport
            {
                SchemaVersion = WordReport.CurrentSchemaVersion,
                Edition = edition.ToString(),
                Standards =
                [
                    .. files.AsParallel().AsOrdered().WithCancellation(cancellationToken)
                        .WithDegreeOfParallelism(Math.Clamp(Environment.ProcessorCount / 2, 1, 8))
                        .Select(each => this.Compare(each.Designation, each.Files, each.Requirements)),
                ],
                Missing =
                [
                    .. standards.Where(standard => standard.Status == StandardStatus.Active).Select(standard => standard.Designation)
                        .Except(files.Select(each => each.Designation), StringComparer.Ordinal),
                ],
            };
        }

        /// <summary>Finds the Word files of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The files, the annexes that are a file of their own last.</returns>
        private List<FileInfo> FilesOf(EditionId edition, StandardDesignation standard)
        {
            var folder = this.layout.Word(edition, standard);

            return folder.Exists
                ? [.. folder.EnumerateFiles("*.docx").OrderBy(file => WordFileName.IsAnnex(file.Name)).ThenBy(file => file.Name, StringComparer.Ordinal)]
                : [];
        }

        /// <summary>Compares the Word files of a standard with its requirements.</summary>
        /// <param name="designation">The standard.</param>
        /// <param name="files">Its files.</param>
        /// <param name="requirements">Its requirements.</param>
        /// <returns>How well they fit.</returns>
        private WordStandard Compare(string designation, List<FileInfo> files, IReadOnlyList<RequirementRecord> requirements)
        {
            var paragraphs = new List<WordParagraph>();
            string? problem = null;

            try
            {
                foreach (var file in files)
                {
                    paragraphs.AddRange(this.reader.Read(file));
                }
            }
            catch (SourceRefusedException exception)
            {
                // Half a standard would look as if the other half is missing from it.
                paragraphs.Clear();
                problem = exception.Message;
            }

            var matches = WordMatcher.Match(requirements, paragraphs);
            var places = matches.Select(match => match.Paragraph).ToHashSet();
            var found = matches.Select(match => match.Requirement).ToHashSet(ReferenceEqualityComparer.Instance);
            var live = requirements.Where(requirement => requirement.Kind != RequirementKind.Deleted).ToList();
            var liveMatches = matches.Where(match => match.Requirement.Kind != RequirementKind.Deleted).ToList();

            return new WordStandard
            {
                Designation = designation,
                Files = [.. files.Select(file => file.Name)],
                Requirements = live.Count,
                ByIdentifier = liveMatches.Count(match => match.Kind == WordMatchKind.Identifier),
                ByText = liveMatches.Count(match => match.Kind == WordMatchKind.Text),
                BySimilarText = liveMatches.Count(match => match.Kind == WordMatchKind.SimilarText),
                NotFound = [.. live.Where(requirement => !found.Contains(requirement)).Select(requirement => requirement.Number ?? requirement.SourceId)],
                Unknown = Enumerable.Range(0, paragraphs.Count).Count(index =>
                    WordMatcher.IsRequirement(paragraphs[index]) && !places.Contains(index) && !EarmNormalizer.IsPlaceholder(paragraphs[index].Text)),
                Problem = problem,
            };
        }
    }
}
