// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    /// <summary>
    /// A standard, clause, annex or requirement that a text points to. It was matched in the text, not
    /// stated by the source.
    /// </summary>
    /// <param name="Text">The reference as printed, such as <c>clause 5.2</c>.</param>
    /// <param name="Standard">The standard it points to, as printed; <c>null</c> for the standard the text is in.</param>
    /// <param name="Address">The address of the target; <c>null</c> when the edition does not hold it.</param>
    public sealed record Reference(string Text, string? Standard, string? Address);
}
