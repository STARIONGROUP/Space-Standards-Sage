// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Everything that changes which editions are installed, or what was generated for them. Each operation
    /// holds <see cref="IEditionOperationLock"/> from start to end, so two at the same time cannot damage an
    /// installation. The command line and the MCP server both change editions through here.
    /// </summary>
    public interface IEditionOperations
    {
        /// <summary>
        /// Imports an edition, generates its knowledge, and makes it the default. An edition that was not
        /// installed before is recorded only once it is generated, so nobody gets answers from half of one.
        /// </summary>
        /// <param name="request">The file and the licence acceptance.</param>
        /// <param name="makeDefault">
        /// Whether it becomes the default of its body. The first edition of a body always does.
        /// </param>
        /// <param name="progress">Told of the import and of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>
        /// What was done. When the generation was refused, the default is what it was, and the imported file
        /// stays, to be replaced by the next try.
        /// </returns>
        /// <exception cref="SourceRefusedException">The file cannot be imported.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        Task<EditionSetup> InstallAsync(
            ImportRequest request,
            bool makeDefault = true,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Downloads an edition, generates its knowledge, and makes it the default, as
        /// <see cref="InstallAsync(ImportRequest, bool, IProgress{KnowledgeProgress}?, CancellationToken)"/> does with a file.
        /// </summary>
        /// <param name="request">The edition and the licence acceptance.</param>
        /// <param name="makeDefault">
        /// Whether it becomes the default of its body. The first edition of a body always does.
        /// </param>
        /// <param name="progress">Told of the download and of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was done.</returns>
        /// <exception cref="SourceRefusedException">The edition cannot be downloaded.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        Task<EditionSetup> InstallAsync(
            FetchRequest request,
            bool makeDefault = true,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default);

        /// <summary>Downloads an edition and records it, without generating its knowledge.</summary>
        /// <param name="request">The edition and the licence acceptance.</param>
        /// <param name="progress">Told of the download.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was recorded.</returns>
        /// <exception cref="SourceRefusedException">The edition cannot be downloaded.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        Task<InstalledEdition> FetchAsync(
            FetchRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Imports an edition and records it, without generating its knowledge.</summary>
        /// <param name="request">The file and the licence acceptance.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was recorded.</returns>
        /// <exception cref="SourceRefusedException">The file cannot be imported.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        Task<InstalledEdition> ImportAsync(ImportRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Imports documents of standards into an installed edition, such as the Word files of ECSS, generates its
        /// knowledge with them, and reports how well they fit its requirements.
        /// </summary>
        /// <param name="request">
        /// The file or package, the licence acceptance, and the edition; <c>null</c> for the default one.
        /// </param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was imported, and how well every document of the edition fits.</returns>
        /// <exception cref="SourceRefusedException">Nothing can be imported.</exception>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, its knowledge cannot be generated, or another operation is under way.
        /// </exception>
        Task<DocumentsSetup> ImportDocumentsAsync(
            ImportRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Generates the knowledge of installed editions.</summary>
        /// <param name="edition">The edition; <c>null</c> for every installed one.</param>
        /// <param name="artifact">Only this artifact; <c>null</c> for every one.</param>
        /// <param name="progress">Told of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was done for each edition. It stops at the first that is refused.</returns>
        /// <exception cref="ArgumentException">Nothing generates <paramref name="artifact"/>.</exception>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, or none is, or another operation is under way.
        /// </exception>
        Task<IReadOnlyList<SageBuild>> GenerateAsync(
            EditionId? edition = null,
            string? artifact = null,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default);

        /// <summary>Makes an installed edition the default of its body.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>The default now and before.</returns>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, or another operation is under way.
        /// </exception>
        Task<EditionSelection> UseAsync(EditionId edition, CancellationToken cancellationToken = default);

        /// <summary>Deletes an edition: its record, its knowledge and the imported file.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="force">Whether to remove it when it is the only one of its body.</param>
        /// <param name="cancellationToken">Cancels the operation before anything is deleted.</param>
        /// <returns>A task that ends when it is gone.</returns>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, is the default while there are others, is the only one and
        /// <paramref name="force"/> is not set, or another operation is under way.
        /// </exception>
        Task RemoveAsync(EditionId edition, bool force = false, CancellationToken cancellationToken = default);
    }
}
