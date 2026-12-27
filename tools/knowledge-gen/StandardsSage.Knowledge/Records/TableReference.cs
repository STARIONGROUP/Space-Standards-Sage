// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    /// <summary>
    /// A reference of a requirement to a table or figure that was not found.
    /// </summary>
    /// <param name="Requirement">The source identifier of the requirement.</param>
    /// <param name="Kind">What it refers to.</param>
    /// <param name="Number">The number.</param>
    /// <param name="Document">
    /// The other document that it is in, as printed; <c>null</c> when it is to be in the standard itself.
    /// </param>
    public sealed record TableReference(string Requirement, TableKind Kind, string Number, string? Document);
}
