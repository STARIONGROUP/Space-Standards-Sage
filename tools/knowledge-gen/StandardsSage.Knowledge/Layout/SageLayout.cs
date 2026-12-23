// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Layout
{
    using System;
    using System.IO;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// The layout, resolved from one root.
    /// </summary>
    public sealed class SageLayout : ISageLayout
    {
        /// <summary>The folder holding the files a user obtained.</summary>
        public const string SourcesFolder = "sources";

        /// <summary>The folder holding the generated knowledge.</summary>
        public const string KnowledgeFolder = "knowledge";

        /// <summary>The file that tells a checkout of this repository from any other folder.</summary>
        public const string CheckoutMarker = "standards-sage.slnx";

        /// <summary>Initializes a new instance of the <see cref="SageLayout"/> class.</summary>
        /// <param name="root">The folder that holds <c>sources/</c> and <c>knowledge/</c>.</param>
        public SageLayout(DirectoryInfo root)
        {
            ArgumentNullException.ThrowIfNull(root);

            this.Root = root;
        }

        /// <inheritdoc/>
        public DirectoryInfo Root { get; }

        /// <inheritdoc/>
        public FileInfo EditionManifest =>
            new(Path.Combine(this.Root.FullName, KnowledgeFolder, Editions.EditionManifest.FileName));

        /// <summary>
        /// Walks up from <paramref name="start"/> looking for a checkout of this repository.
        /// </summary>
        /// <param name="start">Where to start; defaults to the running assembly's folder.</param>
        /// <returns>
        /// The folder that holds <c>sources/</c>, <c>knowledge/</c> and <see cref="CheckoutMarker"/>, or
        /// <c>null</c> when there is none. The two folders alone are not enough: a user's own project may
        /// well have folders of those names.
        /// </returns>
        public static DirectoryInfo? FindCheckout(DirectoryInfo? start = null)
        {
            for (var directory = start ?? new DirectoryInfo(AppContext.BaseDirectory);
                 directory is not null;
                 directory = directory.Parent)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, SourcesFolder))
                    && Directory.Exists(Path.Combine(directory.FullName, KnowledgeFolder))
                    && File.Exists(Path.Combine(directory.FullName, CheckoutMarker)))
                {
                    return directory;
                }
            }

            return null;
        }

        /// <inheritdoc/>
        public DirectoryInfo Sources(EditionId edition) => this.EditionFolder(SourcesFolder, edition);

        /// <inheritdoc/>
        public DirectoryInfo Knowledge(EditionId edition) => this.EditionFolder(KnowledgeFolder, edition);

        /// <summary>Resolves an edition's folder below one of the two top folders.</summary>
        /// <param name="folder">The top folder.</param>
        /// <param name="edition">The edition.</param>
        /// <returns>The folder, whether or not it exists.</returns>
        private DirectoryInfo EditionFolder(string folder, EditionId edition)
        {
            ArgumentNullException.ThrowIfNull(edition);

            return new DirectoryInfo(Path.Combine(this.Root.FullName, folder, edition.Body, edition.ToString()));
        }
    }
}
