// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// What a reference to a standard can point to: its requirement numbers, and the clauses they sit in
    /// with the clauses above those.
    /// </summary>
    internal sealed class StandardIndex
    {
        /// <summary>Initializes a new instance of the <see cref="StandardIndex"/> class.</summary>
        /// <param name="designation">The standard.</param>
        /// <param name="status">Its status.</param>
        /// <param name="numbers">The requirement numbers.</param>
        public StandardIndex(StandardDesignation designation, StandardStatus status, IEnumerable<string> numbers)
        {
            this.Designation = designation;
            this.Status = status;
            this.Numbers = numbers.ToHashSet(StringComparer.Ordinal);

            var clauses = new HashSet<string>(StringComparer.Ordinal);

            foreach (var number in this.Numbers)
            {
                for (var clause = RequirementNumber.ClauseOf(number);
                     clause is not null && clauses.Add(clause);
                     clause = clause.LastIndexOf('.') is > 0 and var dot ? clause[..dot] : null)
                {
                }
            }

            this.Clauses = clauses;
        }

        /// <summary>Gets the standard.</summary>
        public StandardDesignation Designation { get; }

        /// <summary>Gets its status.</summary>
        public StandardStatus Status { get; }

        /// <summary>Gets the requirement numbers.</summary>
        public IReadOnlySet<string> Numbers { get; }

        /// <summary>Gets the clauses and annexes.</summary>
        public IReadOnlySet<string> Clauses { get; }
    }
}
