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
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Generates the requirements of an ECSS edition from its EARM workbook, with the titles of the Word files that were
    /// imported: <c>standards.json</c>, a <c>requirements.json</c> per standard, <c>generation-report.json</c> and
    /// <c>word-report.json</c>.
    /// </summary>
    public sealed class RequirementsGenerator : ISageGenerator
    {
        /// <summary>The artifact this generator produces.</summary>
        public const string ArtifactName = "requirements";

        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads the workbook.</summary>
        private readonly IEarmReader reader;

        /// <summary>Adds what the Word files have.</summary>
        private readonly WordEnrichment wordFiles;

        /// <summary>Initializes a new instance of the <see cref="RequirementsGenerator"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads the workbook.</param>
        /// <param name="wordFiles">Adds what the Word files have.</param>
        public RequirementsGenerator(ISageLayout layout, IEarmReader reader, WordEnrichment wordFiles)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(wordFiles);

            this.layout = layout;
            this.reader = reader;
            this.wordFiles = wordFiles;
        }

        /// <summary>Gets what this generator produces: <see cref="ArtifactName"/>.</summary>
        public string Artifact => ArtifactName;

        /// <summary>Gets where this generator sits in a full run: first, since the others read what it writes.</summary>
        public int Order => 10;

        /// <summary>Generates the requirements of each standard of an edition, the list of the standards and the reports.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>
        /// What was written, or a <see cref="GenerationOutcome.Skipped"/> result when there is no EARM workbook of the
        /// edition.
        /// </returns>
        /// <exception cref="GenerationRefusedException">The workbook is there, but its output would be wrong.</exception>
        public async Task<GenerationResult> GenerateAsync(EditionId edition, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            var workbook = new FileInfo(Path.Combine(this.layout.Sources(edition).FullName, EcssSource.WorkbookFileName));

            if (!string.Equals(edition.Body, EcssSource.BodyName, StringComparison.Ordinal) || !workbook.Exists)
            {
                return GenerationResult.Skipped($"there is no EARM workbook of {edition}; import one first");
            }

            NormalizedEarm earm;

            try
            {
                earm = EarmNormalizer.Normalize(edition, this.reader.Read(workbook), cancellationToken);
            }
            catch (SourceRefusedException exception)
            {
                throw new GenerationRefusedException(exception.Message, exception);
            }

            if (EcssGlossary.In(this.layout.Word(edition)) is { } glossary)
            {
                earm = EcssGlossary.AddTo(earm, glossary);
            }

            (earm, var report) = this.wordFiles.Enrich(edition, earm, cancellationToken);

            var json = RecordsJsonContext.Readable;
            var written = new List<FileInfo>();

            foreach (var document in earm.Requirements)
            {
                written.Add(await WriteAsync(
                    this.layout.Requirements(edition, StandardDesignation.Parse(document.Designation)),
                    RecordsJsonContext.Render(document, json.RequirementsDocument),
                    cancellationToken));
            }

            this.RemoveOthers(edition, written);

            // The list of standards comes last, so it never names a file that is not there yet.
            written.Add(await WriteAsync(
                this.layout.GenerationReport(edition),
                RecordsJsonContext.Render(earm.Report, json.GenerationReport),
                cancellationToken));
            written.Add(await WriteAsync(
                this.layout.WordReport(edition),
                RecordsJsonContext.Render(report, json.WordReport),
                cancellationToken));
            written.Add(await WriteAsync(
                this.layout.Standards(edition),
                RecordsJsonContext.Render(earm.Standards, json.StandardsDocument),
                cancellationToken));

            return GenerationResult.Generated(written);
        }

        /// <summary>Writes a file, in a folder that need not exist yet.</summary>
        /// <param name="file">The file.</param>
        /// <param name="content">The content.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>The file.</returns>
        private static async Task<FileInfo> WriteAsync(FileInfo file, string content, CancellationToken cancellationToken)
        {
            await ReaderSafeFile.WriteAllTextAsync(file.FullName, content, cancellationToken);

            return file;
        }

        /// <summary>
        /// Removes the requirements of standards that an earlier generation wrote and this one did not. They
        /// stay behind when an edition is imported again from another file.
        /// </summary>
        /// <param name="edition">The edition.</param>
        /// <param name="written">The files of this generation.</param>
        private void RemoveOthers(EditionId edition, IReadOnlyCollection<FileInfo> written)
        {
            var kept = written.Select(file => file.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var standards = new DirectoryInfo(Path.Combine(this.layout.Knowledge(edition).FullName, SageLayout.StandardsFolder));

            if (!standards.Exists)
            {
                return;
            }

            foreach (var folder in standards.GetDirectories())
            {
                var file = new FileInfo(Path.Combine(folder.FullName, SageLayout.RequirementsFileName));

                if (file.Exists && !kept.Contains(file.FullName))
                {
                    file.Delete();
                }
            }
        }
    }
}
