// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    using Quillwright.Doc;

    /// <summary>
    /// Converts with Quillwright, the only place that knows it. Text that was deleted with tracked changes can come
    /// back as if it was never deleted.
    /// </summary>
    public sealed class LegacyWordConverter : ILegacyWordConverter
    {
        /// <summary>How long a file can take.</summary>
        private readonly TimeSpan limit;

        /// <summary>Initializes a new instance of the <see cref="LegacyWordConverter"/> class.</summary>
        /// <param name="options">Say how long a file can take.</param>
        public LegacyWordConverter(SageKnowledgeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            this.limit = options.ConversionLimit;
        }

        /// <summary>Converts a file.</summary>
        /// <param name="source">The file.</param>
        /// <param name="target">Where the converted file goes. It must not exist.</param>
        /// <param name="cancellationToken">Cancels the conversion.</param>
        /// <returns>A task that ends when it is written.</returns>
        /// <exception cref="SourceRefusedException">It cannot be converted, or not within the limit.</exception>
        public async Task ConvertAsync(FileInfo source, FileInfo target, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(target);

            byte[] converted;

            try
            {
                // A damaged file can keep a converter busy for ever, and it need not listen to a cancellation. So the
                // waiting ends in any case, and the file is written here, never by work that was given up on.
                converted = await Task.Run(() => ConvertAsync(source, cancellationToken), cancellationToken)
                    .WaitAsync(this.limit, cancellationToken);
            }
            catch (TimeoutException exception)
            {
                throw new SourceRefusedException(
                    $"'{source.Name}' is not converted within {this.limit.TotalSeconds:0} seconds; save it as .docx with Word, and import that",
                    exception);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // What a converter throws on a file it does not understand can be anything.
                throw new SourceRefusedException(
                    $"'{source.Name}' cannot be converted: {exception.Message.TrimEnd('.')}; save it as .docx with Word, and import that",
                    exception);
            }

            await using var output = new FileStream(target.FullName, FileMode.CreateNew, FileAccess.Write);
            await output.WriteAsync(converted, cancellationToken);
        }

        /// <summary>Converts a file in memory.</summary>
        /// <param name="source">The file.</param>
        /// <param name="cancellationToken">Cancels the conversion.</param>
        /// <returns>The converted file.</returns>
        private static async Task<byte[]> ConvertAsync(FileInfo source, CancellationToken cancellationToken)
        {
            using var copy = new MemoryStream();

            // Read in full first, so that a conversion that is given up on does not keep the file open.
            await using (var file = new FileStream(source.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                await file.CopyToAsync(copy, cancellationToken);
            }

            var content = copy.ToArray();
            LegacyWordRepair.Repair(content);

            using var input = new MemoryStream(content);
            using var output = new MemoryStream();

            var document = await DocReader.LoadAsync(input, cancellationToken);
            await document.SaveAsync(output, cancellationToken: cancellationToken);

            return output.ToArray();
        }
    }
}
