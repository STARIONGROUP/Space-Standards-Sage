// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.Collections.Generic;
    using System.IO;

    /// <summary>
    /// Reads an EARM workbook. The only part that knows how its sheets and columns are laid out.
    /// </summary>
    public interface IEarmReader
    {
        /// <summary>Checks that the workbook has the sheets and columns the reader needs, without reading the data.</summary>
        /// <param name="workbook">The workbook.</param>
        /// <exception cref="SourceRefusedException">It is not a workbook, or a sheet or column is missing.</exception>
        void Check(FileInfo workbook);

        /// <summary>
        /// Reads every row of the data sheets that holds something, in the order of the workbook.
        /// </summary>
        /// <param name="workbook">The workbook.</param>
        /// <returns>The rows, read while they are enumerated.</returns>
        /// <exception cref="SourceRefusedException">
        /// While enumerating: it is not a workbook, a sheet or column is missing, or a row does not say whether
        /// its standard is current.
        /// </exception>
        IEnumerable<EarmRow> Read(FileInfo workbook);
    }
}
