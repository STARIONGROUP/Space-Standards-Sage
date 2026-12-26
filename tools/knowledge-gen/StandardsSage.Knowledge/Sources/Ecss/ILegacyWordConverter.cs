// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Turns a file in the older format of Word (<c>.doc</c>) into the newer one (<c>.docx</c>).
    /// </summary>
    public interface ILegacyWordConverter
    {
        /// <summary>Converts a file.</summary>
        /// <param name="source">The file.</param>
        /// <param name="target">Where the converted file goes. It must not exist.</param>
        /// <param name="cancellationToken">Cancels the conversion.</param>
        /// <returns>A task that ends when it is written.</returns>
        /// <exception cref="SourceRefusedException">
        /// It cannot be converted, or not within <see cref="SageKnowledgeOptions.ConversionLimit"/>.
        /// </exception>
        Task ConvertAsync(FileInfo source, FileInfo target, CancellationToken cancellationToken = default);
    }
}
