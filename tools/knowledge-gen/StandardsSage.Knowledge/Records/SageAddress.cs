// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Records
{
    using System;
    using System.Diagnostics.CodeAnalysis;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// A <c>standardssage://</c> address. It says what kind of thing it names, so nothing is guessed from
    /// the shape of a number, and it always holds its edition, so it keeps naming the same text.
    /// </summary>
    public sealed record SageAddress
    {
        /// <summary>What stands before the position of a table or definition in its address, since a number can be a position too.</summary>
        internal const char PositionMark = '~';

        /// <summary>What every address starts with.</summary>
        private const string Scheme = "standardssage://";

        /// <summary>Initializes a new instance of the <see cref="SageAddress"/> class.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="designation">The standard.</param>
        /// <param name="kind">What it names.</param>
        /// <param name="target">What it names in the standard; <c>null</c> for the standard itself.</param>
        private SageAddress(EditionId edition, StandardDesignation designation, SageAddressKind kind, string? target)
        {
            this.Edition = edition;
            this.Designation = designation;
            this.Kind = kind;
            this.Target = target;
        }

        /// <summary>Gets the edition.</summary>
        public EditionId Edition { get; }

        /// <summary>Gets the standard.</summary>
        public StandardDesignation Designation { get; }

        /// <summary>Gets what kind of thing it names.</summary>
        public SageAddressKind Kind { get; }

        /// <summary>
        /// Gets the number, identifier or term, as printed and not encoded; <c>null</c> when the address names
        /// the standard itself.
        /// </summary>
        public string? Target { get; }

        /// <summary>The address of a standard.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <returns>The address.</returns>
        public static string Standard(EditionId edition, StandardDesignation standard) =>
            new SageAddress(edition, standard, SageAddressKind.Standard, null).ToString();

        /// <summary>The address of a requirement, by the number people cite.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="number">The number.</param>
        /// <returns>The address.</returns>
        public static string Requirement(EditionId edition, StandardDesignation standard, string number) =>
            new SageAddress(edition, standard, SageAddressKind.Requirement, number).ToString();

        /// <summary>
        /// The address of exactly one record, by the identifier of the source: the form for a record without a
        /// number, or with a shared one.
        /// </summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="sourceId">The identifier.</param>
        /// <returns>The address.</returns>
        public static string SourceId(EditionId edition, StandardDesignation standard, string sourceId) =>
            new SageAddress(edition, standard, SageAddressKind.SourceId, sourceId).ToString();

        /// <summary>The address of a clause or annex.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="clause">The clause.</param>
        /// <returns>The address.</returns>
        public static string Clause(EditionId edition, StandardDesignation standard, string clause) =>
            new SageAddress(edition, standard, SageAddressKind.Clause, clause).ToString();

        /// <summary>The address of a table or figure.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="kind">What it is.</param>
        /// <param name="target">
        /// Its number, or <see cref="PositionMark"/> and its position in the standard: the form for one without a number, or
        /// with a shared one.
        /// </param>
        /// <returns>The address.</returns>
        public static string Table(EditionId edition, StandardDesignation standard, TableKind kind, string target) =>
            new SageAddress(edition, standard, kind == TableKind.Table ? SageAddressKind.Table : SageAddressKind.Figure, target).ToString();

        /// <summary>The address of a definition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="standard">The standard.</param>
        /// <param name="target">
        /// Its term, or <see cref="PositionMark"/> and its position among the definitions: the form for a term that the
        /// standard defines more than once.
        /// </param>
        /// <returns>The address.</returns>
        public static string Definition(EditionId edition, StandardDesignation standard, string target) =>
            new SageAddress(edition, standard, SageAddressKind.Definition, target).ToString();

        /// <summary>Reads an address, if the text is one.</summary>
        /// <param name="text">The text.</param>
        /// <param name="address">The address, or <c>null</c>.</param>
        /// <returns><c>true</c> when <paramref name="text"/> has the form of an address.</returns>
        public static bool TryParse(string? text, [NotNullWhen(true)] out SageAddress? address)
        {
            address = null;

            if (text is null || !text.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var parts = text[Scheme.Length..].Split('/');

            if (parts.Length is not (2 or 4)
                || !EditionId.TryParse(parts[0], out var edition)
                || !StandardDesignation.TryParse(Uri.UnescapeDataString(parts[1]), out var designation))
            {
                return false;
            }

            if (parts.Length == 2)
            {
                address = new SageAddress(edition, designation, SageAddressKind.Standard, null);
            }
            else if (KindOf(parts[2]) is { } kind && Uri.UnescapeDataString(parts[3]) is { Length: > 0 } target)
            {
                address = new SageAddress(edition, designation, kind, target);
            }

            return address is not null;
        }

        /// <summary>Writes the address.</summary>
        /// <returns>The address, with the target percent-encoded.</returns>
        public override string ToString() => this.Target is null
            ? $"{Scheme}{this.Edition}/{this.Designation}"
            : $"{Scheme}{this.Edition}/{this.Designation}/{WordOf(this.Kind)}/{Uri.EscapeDataString(this.Target)}";

        /// <summary>The word that stands for a kind in an address.</summary>
        /// <param name="kind">The kind.</param>
        /// <returns>The word.</returns>
        private static string WordOf(SageAddressKind kind) => kind switch
        {
            SageAddressKind.Requirement => "req",
            SageAddressKind.SourceId => "id",
            SageAddressKind.Clause => "clause",
            SageAddressKind.Definition => "def",
            SageAddressKind.Table => "table",
            SageAddressKind.Figure => "figure",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "a standard has no word in its address"),
        };

        /// <summary>The kind a word in an address stands for.</summary>
        /// <param name="word">The word.</param>
        /// <returns>The kind, or <c>null</c> when there is none.</returns>
        private static SageAddressKind? KindOf(string word) => word switch
        {
            "req" => SageAddressKind.Requirement,
            "id" => SageAddressKind.SourceId,
            "clause" => SageAddressKind.Clause,
            "def" => SageAddressKind.Definition,
            "table" => SageAddressKind.Table,
            "figure" => SageAddressKind.Figure,
            _ => null,
        };
    }
}
