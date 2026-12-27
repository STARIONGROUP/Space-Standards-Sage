// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// Generates one file for each standard that has a Word file, from what that holds.
    /// </summary>
    /// <typeparam name="TDocument">The content of the file.</typeparam>
    public abstract class WordFileGenerator<TDocument> : ISageGenerator
        where TDocument : class
    {
        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Reads the Word files of a standard.</summary>
        private readonly WordFolderReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordFileGenerator{TDocument}"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        /// <param name="reader">Reads the Word files of a standard.</param>
        protected WordFileGenerator(ISageLayout layout, WordFolderReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.reader = reader;
        }

        /// <summary>Gets what the generator produces.</summary>
        public abstract string Artifact { get; }

        /// <summary>Gets where the generator sits in a full run. It is after the requirements, which it reads.</summary>
        public abstract int Order { get; }

        /// <summary>Gets the contract to write the file with.</summary>
        protected abstract JsonTypeInfo<TDocument> Contract { get; }

        /// <summary>Generates the file of each standard of an edition that has a Word file that can be read.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>
        /// What was written; a <see cref="GenerationOutcome.Skipped"/> result when the requirements are not generated, and a
        /// <see cref="GenerationOutcome.Nothing"/> result when there is no Word file. A standard without one has no file: that
        /// is how it is known that what the Word file holds is missing.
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
            List<(StandardDesignation Standard, TDocument Document)> documents;

            try
            {
                standards = [.. GeneratedFiles.Standards(this.layout, edition).Standards.Select(standard => StandardDesignation.Parse(standard.Designation))];
                documents =
                [
                    .. standards.AsParallel().AsOrdered().WithCancellation(cancellationToken)
                        .WithDegreeOfParallelism(WordFolderReader.Parallelism)
                        .Select(standard => (Standard: standard, Document: this.Read(edition, standard)))
                        .Where(read => read.Document is not null)
                        .Select(read => (read.Standard, read.Document!)),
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

            foreach (var (standard, document) in documents)
            {
                var file = this.FileOf(this.layout, edition, standard);
                await ReaderSafeFile.WriteAllTextAsync(file.FullName, RecordsJsonContext.Render(document, this.Contract), cancellationToken);
                written.Add(file);
            }

            this.RemoveOthers(edition, written);

            return written.Count > 0
                ? GenerationResult.Generated(written)
                : GenerationResult.Nothing($"no Word file of {edition} is imported that can be read");
        }

        /// <summary>Says where the file of a standard goes.</summary>
        /// <param name="files">Says where the files are.</param>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The file.</returns>
        protected abstract FileInfo FileOf(ISageLayout files, EditionId edition, StandardDesignation standard);

        /// <summary>Makes the content of the file.</summary>
        /// <param name="requirements">The requirements of the standard.</param>
        /// <param name="word">What its Word files hold.</param>
        /// <returns>The content.</returns>
        protected abstract TDocument Of(RequirementsDocument requirements, WordDocuments word);

        /// <summary>Reads the Word files of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The content of the file; <c>null</c> when it has no Word file that can be read.</returns>
        private TDocument? Read(EditionId edition, StandardDesignation standard)
        {
            var document = GeneratedFiles.Requirements(this.layout, edition, standard);

            return this.reader.Read(edition, document) is { Problem: null } word ? this.Of(document, word) : null;
        }

        /// <summary>Removes the files that an earlier generation wrote and this one did not.</summary>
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
                .Select(each => StandardDesignation.TryParse(each.Name, out var standard) ? standard : null)
                .OfType<StandardDesignation>()
                .Select(standard => this.FileOf(this.layout, edition, standard))
                .Where(file => file.Exists && !kept.Contains(file.FullName)))
            {
                file.Delete();
            }
        }
    }
}
