// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System.Collections.Generic;

    /// <summary>
    /// The editions of one body: those installed and those offered.
    /// </summary>
    public sealed record BodyEditions
    {
        /// <summary>Gets the body, such as <c>ecss</c>.</summary>
        public required string Body { get; init; }

        /// <summary>Gets the edition that answers when none is named, or <c>null</c> when none is installed.</summary>
        public string? Default { get; init; }

        /// <summary>Gets the installed editions, newest first.</summary>
        public required IReadOnlyList<string> Installed { get; init; }

        /// <summary>
        /// Gets the newest edition that is offered, when it is newer than every installed one; <c>null</c> when none is. With
        /// <see cref="Warnings"/> there can still be a newer one.
        /// </summary>
        public string? Newer { get; init; }

        /// <summary>Gets what the body offers, newest first.</summary>
        public required IReadOnlyList<OfferedEdition> Offered { get; init; }

        /// <summary>Gets why there can be newer editions than those in <see cref="Offered"/>, for the user.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }
    }
}
