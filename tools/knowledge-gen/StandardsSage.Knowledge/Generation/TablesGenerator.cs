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
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Generates <c>tables.json</c> of each standard that has a Word file.
    /// </summary>
    public sealed class TablesGenerator : ISageGenerator
    {
        /// <summary>The artifact this generator produces.</summary>
        public const string ArtifactName = "tables";

        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads the Word files of a standard.</summary>
        private readonly WordFolderReader reader;

        /// <summary>Initializes a new instance of the <see cref="TablesGenerator"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads the Word files of a standard.</param>
        public TablesGenerator(ISageLayout layout, WordFolderReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.reader = reader;
        }

        /// <summary>Gets what this generator produces: <see cref="ArtifactName"/>.</summary>
        public string Artifact => ArtifactName;

        /// <summary>Gets where this generator sits in a full run: after the requirements, which it reads.</summary>
        public int Order => 20;

        /// <summary>Generates the tables of each standard of an edition that has a Word file that can be read.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>
        /// What was written; a <see cref="GenerationOutcome.Skipped"/> result when the requirements are not generated, and a
        /// <see cref="GenerationOutcome.Nothing"/> result when there is no Word file. A standard without one has no file: that
        /// is how its tables are known to be missing.
        /// </returns>
        /// <exception cref="GenerationRefusedException">The requirements are there, but cannot be read.</exception>
        public async Task<GenerationResult> GenerateAsync(EditionId edition, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            if (!this.layout.Standards(edition).Exists)
            {
                return GenerationResult.Skipped($"the requirements of {edition} are not generated");
            }

            List<StandardDesignation> standards;
            List<TablesDocument> documents;

            try
            {
                standards = [.. GeneratedFiles.Standards(this.layout, edition).Standards.Select(standard => StandardDesignation.Parse(standard.Designation))];
                documents =
                [
                    .. standards.AsParallel().AsOrdered().WithCancellation(cancellationToken)
                        .WithDegreeOfParallelism(WordFolderReader.Parallelism)
                        .Select(standard => this.Read(edition, standard))
                        .OfType<TablesDocument>(),
                ];
            }
            catch (AggregateException exception) when (exception.InnerException is KnowledgeUnreadableException inner)
            {
                throw new GenerationRefusedException(inner.Message, inner);
            }
            catch (KnowledgeUnreadableException exception)
            {
                throw new GenerationRefusedException(exception.Message, exception);
            }

            var written = new List<FileInfo>();

            foreach (var document in documents)
            {
                var file = this.layout.Tables(edition, StandardDesignation.Parse(document.Designation));
                await ReaderSafeFile.WriteAllTextAsync(
                    file.FullName, RecordsJsonContext.Render(document, RecordsJsonContext.Readable.TablesDocument), cancellationToken);
                written.Add(file);
            }

            this.RemoveOthers(edition, written);

            return written.Count > 0
                ? GenerationResult.Generated(written)
                : GenerationResult.Nothing($"no Word file of {edition} is imported that can be read");
        }

        /// <summary>Reads the tables of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The tables; <c>null</c> when it has no Word file that can be read.</returns>
        private TablesDocument? Read(EditionId edition, StandardDesignation standard)
        {
            var document = GeneratedFiles.Requirements(this.layout, edition, standard);

            return this.reader.Read(edition, document) is { Problem: null } word ? WordTables.Of(document, word) : null;
        }

        /// <summary>Removes the tables that an earlier generation wrote and this one did not.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="written">The files of this generation.</param>
        private void RemoveOthers(EditionId edition, IReadOnlyCollection<FileInfo> written)
        {
            var kept = written.Select(file => file.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var folder = new DirectoryInfo(Path.Combine(this.layout.Knowledge(edition).FullName, SageLayout.StandardsFolder));

            if (!folder.Exists)
            {
                return;
            }

            foreach (var file in folder.GetDirectories()
                .Select(standard => new FileInfo(Path.Combine(standard.FullName, SageLayout.TablesFileName)))
                .Where(file => file.Exists && !kept.Contains(file.FullName)))
            {
                file.Delete();
            }
        }
    }
}
