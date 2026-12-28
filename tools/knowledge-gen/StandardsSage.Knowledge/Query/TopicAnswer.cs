// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Query
{
    using System.Collections.Generic;

    /// <summary>
    /// The standards that deal with a topic. That a standard is among them does not make it applicable to a project.
    /// </summary>
    public sealed record TopicAnswer
    {
        /// <summary>Gets the standards that write most about the topic, best first.</summary>
        public required IReadOnlyList<TopicStandard> Standards { get; init; }

        /// <summary>Gets how many standards have a requirement with any word of the topic. Most of them deal with something else.</summary>
        public required int Total { get; init; }

        /// <summary>
        /// Gets what is known to be wrong with the standards that were found. <c>null</c> does not prove that they deal with the
        /// topic.
        /// </summary>
        public required SearchCoverage? Coverage { get; init; }

        /// <summary>Gets the standards and abbreviations of the topic that no requirement of the standards given here names.</summary>
        public required IReadOnlyList<string> Unmatched { get; init; }
    }
}
