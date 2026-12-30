// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// Where the standards of one body come from.
    /// </summary>
    /// <remarks>
    /// Registered as a collection: adding a body adds a source, and nothing else changes. A source puts
    /// the files in place; recording the edition in the manifest is left to the operation that calls it.
    /// </remarks>
    public interface IStandardsSource
    {
        /// <summary>Gets the body, as an <see cref="EditionId"/> holds it, such as <c>ecss</c>.</summary>
        string Body { get; }

        /// <summary>Gets the copyright notice that goes with every text of this body.</summary>
        string Copyright { get; }

        /// <summary>
        /// Gets the standard that defines the terms the others use, without its issue, such as <c>ECSS-S-ST-00-01</c>;
        /// <c>null</c> when the body has none.
        /// </summary>
        string? Glossary { get; }

        /// <summary>Tells whether a standard's identifier is one of this body's.</summary>
        /// <param name="standardIdentifier">The identifier, such as <c>ECSS-E-ST-10-02</c>.</param>
        /// <returns><c>true</c> when it is.</returns>
        bool Owns(string standardIdentifier);

        /// <summary>Asks the body which editions it offers. This uses the network.</summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>
        /// The editions. When the body cannot be asked, they are those that are known without it, and a warning says why.
        /// </returns>
        Task<EditionOffers> DiscoverAsync(CancellationToken cancellationToken = default);

        /// <summary>Downloads an edition into its sources folder, replacing an earlier copy. This uses the network.</summary>
        /// <param name="request">The edition and the licence acceptance.</param>
        /// <param name="progress">Told how much is there.</param>
        /// <param name="cancellationToken">Cancels the download, leaving an earlier copy as it was.</param>
        /// <returns>What to record in the manifest.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, the edition is not offered, or what comes in is not what was published.
        /// </exception>
        Task<InstalledEdition> FetchAsync(
            FetchRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Copies a file the user already has into the edition's sources folder, replacing an earlier copy.</summary>
        /// <param name="request">The file, its edition and the licence acceptance.</param>
        /// <param name="cancellationToken">Cancels the import, leaving an earlier copy as it was.</param>
        /// <returns>What to record in the manifest.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, or the file is missing, unreadable or not what it is said to be.
        /// </exception>
        Task<InstalledEdition> ImportAsync(ImportRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Imports documents of standards beside the source of an installed edition: one file, or a package with files.
        /// They add what the source of the edition does not have.
        /// </summary>
        /// <param name="request">The file, the edition it is for and the licence acceptance.</param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the import, leaving earlier documents as they were.</param>
        /// <returns>What was imported, and what was not and why.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, no edition is named, its knowledge is not generated, or nothing can be imported.
        /// </exception>
        Task<DocumentsImport> ImportDocumentsAsync(
            ImportRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default);
    }
}
