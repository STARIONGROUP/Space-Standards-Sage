// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge
{
    using System.IO;

    /// <summary>
    /// What a caller can vary about the knowledge services. Every setting has a working default.
    /// </summary>
    public sealed class SageKnowledgeOptions
    {
        /// <summary>
        /// Gets or sets the folder that holds <c>sources/</c> and <c>knowledge/</c>. When it is
        /// <c>null</c>, <see cref="Layout.SageHome.ResolveRoot"/> decides.
        /// </summary>
        public DirectoryInfo? RepositoryRoot { get; set; }
    }
}
