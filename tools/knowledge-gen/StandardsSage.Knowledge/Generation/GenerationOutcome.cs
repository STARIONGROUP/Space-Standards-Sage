// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Generation
{
    /// <summary>
    /// What became of one artifact. There is no value for a failure: a generator that cannot give correct
    /// output throws, since a caller could easily overlook a status.
    /// </summary>
    public enum GenerationOutcome
    {
        /// <summary>The artifact was written.</summary>
        Generated,

        /// <summary>Its inputs are not there.</summary>
        Skipped,

        /// <summary>
        /// There is nothing to write, because the user did not import something that is optional. That is not a failure.
        /// </summary>
        Nothing,
    }
}
