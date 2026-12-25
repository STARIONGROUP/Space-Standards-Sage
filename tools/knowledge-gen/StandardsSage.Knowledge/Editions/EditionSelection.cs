// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    /// <summary>A choice of the default edition of a body.</summary>
    /// <param name="Edition">The default now.</param>
    /// <param name="Previous">The default before.</param>
    public sealed record EditionSelection(EditionId Edition, EditionId Previous)
    {
        /// <summary>Gets a value indicating whether the default is another one than before.</summary>
        public bool Changed => this.Edition != this.Previous;
    }
}
