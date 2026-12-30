// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge
{
    using System;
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

        /// <summary>
        /// Gets or sets how long an operation on the editions waits for another one to end. Zero, the default,
        /// refuses at once.
        /// </summary>
        public TimeSpan OperationWait { get; set; }

        /// <summary>
        /// Gets or sets how long converting one Word file from the older format can take. A file of a standard takes
        /// about a second.
        /// </summary>
        public TimeSpan ConversionLimit { get; set; } = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Gets or sets how long a download can stand still before it is given up.
        /// </summary>
        public TimeSpan DownloadStall { get; set; } = TimeSpan.FromMinutes(1);
    }
}
