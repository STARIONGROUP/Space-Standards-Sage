// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    using System;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Search;

    /// <summary>
    /// Generates <c>search-index.json</c> of an edition from its generated requirements.
    /// </summary>
    public sealed class SearchIndexGenerator : ISageGenerator
    {
        /// <summary>The artifact this generator produces.</summary>
        public const string ArtifactName = "search-index";

        /// <summary>Says where the files are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Initializes a new instance of the <see cref="SearchIndexGenerator"/> class.</summary>
        /// <param name="layout">Says where the files are.</param>
        public SearchIndexGenerator(ISageLayout layout)
        {
            ArgumentNullException.ThrowIfNull(layout);

            this.layout = layout;
        }

        /// <summary>Gets what this generator produces: <see cref="ArtifactName"/>.</summary>
        public string Artifact => ArtifactName;

        /// <summary>Gets where this generator sits in a full run: after the requirements, the tables and the definitions, which it reads.</summary>
        public int Order => 40;

        /// <summary>Generates the search index of an edition.</summary>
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

            SearchIndexDocument index;

            try
            {
                index = SearchIndexDocument.Build(
                    edition.ToString(),
                    GeneratedFiles.Standards(this.layout, edition).Standards.Select(standard =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var designation = StandardDesignation.Parse(standard.Designation);

                        return (
                            standard.Title,
                            GeneratedFiles.Requirements(this.layout, edition, designation),
                            GeneratedFiles.Tables(this.layout, edition, designation),
                            GeneratedFiles.Definitions(this.layout, edition, designation));
                    }));
            }
            catch (KnowledgeUnreadableException exception)
            {
                throw new GenerationRefusedException(exception.Message, exception);
            }

            var file = this.layout.SearchIndex(edition);

            await ReaderSafeFile.WriteAllTextAsync(
                file.FullName,
                JsonSerializer.Serialize(index, SearchIndexJsonContext.Default.SearchIndexDocument) + "\n",
                cancellationToken);

            return GenerationResult.Generated([file]);
        }
    }
}
