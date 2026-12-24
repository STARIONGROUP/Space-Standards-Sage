// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    /// <summary>
    /// The status of the standard a row of the EARM belongs to.
    /// </summary>
    public enum EarmStatus
    {
        /// <summary>The standard is current.</summary>
        Current,

        /// <summary>A later revision replaced the standard.</summary>
        Superseded,
    }
}
