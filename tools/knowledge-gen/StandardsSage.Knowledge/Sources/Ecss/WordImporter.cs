// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// Copies the Word files of standards into the sources of an edition, in a folder per standard, each in the newer
    /// format of Word.
    /// </summary>
    public sealed class WordImporter
    {
        /// <summary>The endings of the files that are read.</summary>
        private static readonly string[] Endings = [".doc", ".docx", ".docm"];

        /// <summary>Says where the files go.</summary>
        private readonly ISageLayout layout;

        /// <summary>Converts a file in the older format.</summary>
        private readonly ILegacyWordConverter converter;

        /// <summary>Checks that a file can be read.</summary>
        private readonly IWordReader reader;

        /// <summary>Initializes a new instance of the <see cref="WordImporter"/> class.</summary>
        /// <param name="layout">Says where the files go.</param>
        /// <param name="converter">Converts a file in the older format.</param>
        /// <param name="reader">Checks that a file can be read.</param>
        public WordImporter(ISageLayout layout, ILegacyWordConverter converter, IWordReader reader)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(converter);
            ArgumentNullException.ThrowIfNull(reader);

            this.layout = layout;
            this.converter = converter;
            this.reader = reader;
        }

        /// <summary>Imports a Word file, or every Word file in a package.</summary>
        /// <param name="file">The file, or a <c>.zip</c> with files.</param>
        /// <param name="edition">The edition they are for.</param>
        /// <param name="standards">The standards of the edition.</param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the import. What was imported before stays as it was.</param>
        /// <returns>What was imported, and what was not.</returns>
        /// <exception cref="SourceRefusedException">There is no such file, it is no package, or nothing in it can be imported.</exception>
        public async Task<DocumentsImport> ImportAsync(
            FileInfo file,
            EditionId edition,
            IReadOnlyList<StandardDesignation> standards,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(edition);
            ArgumentNullException.ThrowIfNull(standards);

            if (!file.Exists)
            {
                throw new SourceRefusedException($"there is no file '{file.FullName}'");
            }

            var work = Directory.CreateDirectory(Path.Combine(this.layout.Sources(edition).FullName, $"word.{Guid.NewGuid():N}.tmp"));

            try
            {
                var candidates = string.Equals(file.Extension, ".zip", StringComparison.OrdinalIgnoreCase)
                    ? await UnpackAsync(file, work, cancellationToken)
                    : [file];

                var (ready, refused) = await this.PrepareAsync(candidates, edition, standards, work, progress, cancellationToken);

                if (ready.Count == 0)
                {
                    throw new SourceRefusedException(refused.Count switch
                    {
                        0 => $"'{file.Name}' holds no Word file",
                        1 => refused[0].Reason,
                        _ => $"none of the {refused.Count} Word files in '{file.Name}' can be imported; the first: {refused[0].Reason}",
                    });
                }

                cancellationToken.ThrowIfCancellationRequested();

                foreach (var (document, prepared) in ready)
                {
                    this.Place(edition, document, prepared);
                }

                return new DocumentsImport([.. ready.Select(each => each.Document)], refused);
            }
            finally
            {
                work.Delete(recursive: true);
            }
        }

        /// <summary>Takes the Word files out of a package.</summary>
        /// <param name="package">The package.</param>
        /// <param name="work">The folder to put them in.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>
        /// The files by name, those in the older format last: of a standard in both formats the newer one is used, which
        /// needs no conversion.
        /// </returns>
        /// <exception cref="SourceRefusedException">It is no package.</exception>
        private static async Task<List<FileInfo>> UnpackAsync(FileInfo package, DirectoryInfo work, CancellationToken cancellationToken)
        {
            var files = new List<FileInfo>();

            try
            {
                await using var stream = new FileStream(package.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                await using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

                foreach (var entry in archive.Entries.Where(entry => IsWord(entry.Name))
                    .OrderBy(entry => IsOlderFormat(entry.Name))
                    .ThenBy(entry => entry.Name, StringComparer.Ordinal)
                    .ThenBy(entry => entry.FullName, StringComparer.Ordinal))
                {
                    // Only the name is used, and never a path from the package, which could point anywhere. A folder for
                    // each keeps two files with the same name apart.
                    var folder = work.CreateSubdirectory($"{files.Count}.package");
                    var target = new FileInfo(Path.Combine(folder.FullName, Path.GetFileName(entry.Name)));

                    await entry.ExtractToFileAsync(target.FullName, cancellationToken);
                    files.Add(target);
                }
            }
            catch (InvalidDataException exception)
            {
                throw new SourceRefusedException($"'{package.Name}' cannot be opened as a package: {exception.Message}", exception);
            }

            return files;
        }

        /// <summary>Whether a file is one of Word.</summary>
        /// <param name="name">Its name.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsWord(string name) => Endings.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether a file is in the older format of Word.</summary>
        /// <param name="name">Its name.</param>
        /// <returns><c>true</c> when it is.</returns>
        private static bool IsOlderFormat(string name) => string.Equals(Path.GetExtension(name), ".doc", StringComparison.OrdinalIgnoreCase);

        /// <summary>Copies the content of a file, and not its attributes: a copy that is read-only could not be replaced.</summary>
        /// <param name="source">The file.</param>
        /// <param name="target">The copy.</param>
        /// <param name="cancellationToken">Cancels the copy.</param>
        /// <returns>A task that ends when it is copied.</returns>
        private static async Task CopyAsync(FileInfo source, FileInfo target, CancellationToken cancellationToken)
        {
            await using var input = new FileStream(source.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            await using var output = new FileStream(target.FullName, FileMode.CreateNew, FileAccess.Write);

            await input.CopyToAsync(output, cancellationToken);
        }

        /// <summary>Gives the SHA-256 of a file.</summary>
        /// <param name="file">The file.</param>
        /// <param name="cancellationToken">Cancels the reading.</param>
        /// <returns>The hash, in lower-case hexadecimal.</returns>
        private static async Task<string> HashAsync(FileInfo file, CancellationToken cancellationToken)
        {
            await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

            return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken));
        }

        /// <summary>Makes files ready, a few at a time.</summary>
        /// <param name="files">The files.</param>
        /// <param name="edition">The edition they are for.</param>
        /// <param name="standards">The standards of the edition.</param>
        /// <param name="work">The folder to work in.</param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>The files that are ready and those that are refused, in the order of <paramref name="files"/>.</returns>
        private async Task<(List<(EditionDocument Document, FileInfo Prepared)> Ready, List<RefusedDocument> Refused)> PrepareAsync(
            List<FileInfo> files,
            EditionId edition,
            IReadOnlyList<StandardDesignation> standards,
            DirectoryInfo work,
            IProgress<KnowledgeProgress>? progress,
            CancellationToken cancellationToken)
        {
            var results = new (EditionDocument? Document, FileInfo? Prepared, string? Reason)[files.Count];
            var done = 0;
            var several = new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2),
            };

            await Parallel.ForAsync(0, files.Count, several, async (index, token) =>
            {
                // It has its own name already, so that a message about it names the file the user knows.
                var prepared = new FileInfo(Path.Combine(
                    work.CreateSubdirectory($"{index}.ready").FullName, $"{Path.GetFileNameWithoutExtension(files[index].Name)}.docx"));

                try
                {
                    results[index] = (await this.PrepareAsync(files[index], edition, standards, prepared, token), prepared, null);
                }
                catch (SourceRefusedException exception)
                {
                    results[index] = (null, null, exception.Message);
                }

                progress?.Report(new KnowledgeProgress(
                    KnowledgeProgress.Import, edition.ToString(), Interlocked.Increment(ref done), files.Count, files[index].Name));
            });

            var ready = new List<(EditionDocument, FileInfo)>();
            var refused = new List<RefusedDocument>();
            var seen = new List<EditionDocument>();

            for (var index = 0; index < files.Count; index++)
            {
                var (document, prepared, reason) = results[index];

                if (document is not null && seen.Find(document.IsSamePart) is { } earlier)
                {
                    reason = $"'{document.FileName}' is left out: the package holds the same part of {document.Standard} in '{earlier.FileName}' too";
                }

                if (reason is null)
                {
                    seen.Add(document!);
                    ready.Add((document!, prepared!));
                }
                else
                {
                    refused.Add(new RefusedDocument(files[index].Name, reason));
                }
            }

            return (ready, refused);
        }

        /// <summary>Makes a file ready: finds its standard, converts it when needed, and checks that it can be read.</summary>
        /// <param name="file">The file.</param>
        /// <param name="edition">The edition it is for.</param>
        /// <param name="standards">The standards of the edition.</param>
        /// <param name="prepared">Where the file goes that is ready.</param>
        /// <param name="cancellationToken">Cancels the work.</param>
        /// <returns>What to record of it.</returns>
        /// <exception cref="SourceRefusedException">It cannot be used.</exception>
        private async Task<EditionDocument> PrepareAsync(
            FileInfo file,
            EditionId edition,
            IReadOnlyList<StandardDesignation> standards,
            FileInfo prepared,
            CancellationToken cancellationToken)
        {
            if (!IsWord(file.Name))
            {
                throw new SourceRefusedException($"'{file.Name}' is not a Word file, or a .zip with Word files");
            }

            if (WordFileName.IsDraft(file.Name))
            {
                throw new SourceRefusedException($"'{file.Name}' is a draft. Import the published standard");
            }

            var standard = WordFileName.Find(file.Name, standards)
                ?? EcssGlossary.OfFile(file.Name)
                ?? throw new SourceRefusedException($"'{file.Name}' is not named after a standard and revision of {edition}");

            if (IsOlderFormat(file.Name))
            {
                await this.converter.ConvertAsync(file, prepared, cancellationToken);
            }
            else
            {
                await CopyAsync(file, prepared, cancellationToken);
            }

            if (this.reader.Read(prepared).Paragraphs.All(paragraph => paragraph.Text.Length == 0))
            {
                throw new SourceRefusedException($"'{file.Name}' holds no text");
            }

            return new EditionDocument
            {
                Standard = standard.ToString(),
                FileName = file.Name,
                Sha256 = await HashAsync(file, cancellationToken),
                IsAnnex = WordFileName.IsAnnex(file.Name),
            };
        }

        /// <summary>Puts a file in the folder of its standard, in the place of the one that was there.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="document">What the file is.</param>
        /// <param name="prepared">The file.</param>
        private void Place(EditionId edition, EditionDocument document, FileInfo prepared)
        {
            var folder = this.layout.Word(edition, StandardDesignation.Parse(document.Standard));
            folder.Create();

            if (!document.IsAnnex)
            {
                // The text of a standard is in one file, whatever the earlier copy was called.
                foreach (var earlier in folder.EnumerateFiles().Where(each => !WordFileName.IsAnnex(each.Name)))
                {
                    earlier.Delete();
                }
            }

            File.Move(prepared.FullName, Path.Combine(folder.FullName, prepared.Name), overwrite: true);
        }
    }
}
