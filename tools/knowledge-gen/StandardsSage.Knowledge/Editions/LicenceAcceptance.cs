// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The user's acceptance of the licence of one body's standards.
    /// </summary>
    public sealed record LicenceAcceptance
    {
        /// <summary>Gets the body whose licence was accepted, such as <c>ecss</c>.</summary>
        [JsonPropertyName("body")]
        public required string Body { get; init; }

        /// <summary>Gets the date it was accepted on.</summary>
        [JsonPropertyName("acceptedOn")]
        public required DateOnly AcceptedOn { get; init; }
    }
}
