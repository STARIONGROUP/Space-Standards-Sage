// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;

    /// <summary>
    /// The ECSS standards, from the EARM: the workbook with every requirement that ECSS publishes.
    /// </summary>
    public sealed class EcssSource : IStandardsSource
    {
        /// <summary>The body.</summary>
        public const string BodyName = "ecss";

        /// <summary>The name of the workbook in an edition's sources folder, whatever it was called before.</summary>
        public const string WorkbookFileName = "earm.xlsx";

        /// <summary>The compiled message of a file that is not a known export (event 1, warning).</summary>
        private static readonly Action<ILogger, string, string, Exception?> UnverifiedMessage =
            LoggerMessage.Define<string, string>(
                LogLevel.Warning,
                new EventId(1, "UnverifiedExport"),
                "'{FileName}' is not an export Standards Sage knows, so {Edition} is imported as unverified");

        /// <summary>Where the sources go.</summary>
        private readonly ISageLayout layout;

        /// <summary>The known exports.</summary>
        private readonly EcssCatalog catalog;

        /// <summary>Checks the workbook.</summary>
        private readonly IEarmReader reader;

        /// <summary>Imports the Word files.</summary>
        private readonly WordImporter wordFiles;

        /// <summary>Gives the date of the licence acceptance.</summary>
        private readonly TimeProvider clock;

        /// <summary>Takes the warning about an unknown export.</summary>
        private readonly ILogger<EcssSource> logger;

        /// <summary>Initializes a new instance of the <see cref="EcssSource"/> class.</summary>
        /// <param name="layout">Says where the sources go.</param>
        /// <param name="catalog">The known exports.</param>
        /// <param name="reader">Checks the workbook.</param>
        /// <param name="wordFiles">Imports the Word files.</param>
        /// <param name="clock">Gives the date of the licence acceptance.</param>
        /// <param name="logger">Takes the warning about an unknown export.</param>
        public EcssSource(
            ISageLayout layout,
            EcssCatalog catalog,
            IEarmReader reader,
            WordImporter wordFiles,
            TimeProvider clock,
            ILogger<EcssSource> logger)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(catalog);
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(wordFiles);
            ArgumentNullException.ThrowIfNull(clock);
            ArgumentNullException.ThrowIfNull(logger);

            this.layout = layout;
            this.catalog = catalog;
            this.reader = reader;
            this.wordFiles = wordFiles;
            this.clock = clock;
            this.logger = logger;
        }

        /// <summary>Gets the body: <see cref="BodyName"/>.</summary>
        public string Body => BodyName;

        /// <summary>Gets the copyright notice that goes with every text of ECSS.</summary>
        public string Copyright => "Copyright \u00A9 European Space Agency for the members of ECSS";

        /// <summary>Gets the ECSS glossary of terms, without its issue. The EARM does not have it, so it takes its Word file.</summary>
        public string? Glossary => EcssGlossary.Standard;

        /// <summary>Tells whether a standard's identifier is one of ECSS: it starts with <c>ECSS-</c>.</summary>
        /// <param name="standardIdentifier">The identifier, such as <c>ECSS-E-ST-10-02</c>.</param>
        /// <returns><c>true</c> when it is.</returns>
        public bool Owns(string standardIdentifier)
        {
            ArgumentNullException.ThrowIfNull(standardIdentifier);

            return standardIdentifier.StartsWith("ECSS-", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Asks ECSS which editions it offers. This is not built yet.</summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Nothing: it always throws.</returns>
        /// <exception cref="NotSupportedException">Always: discovery is not built yet.</exception>
        public Task<IReadOnlyList<EditionOffer>> DiscoverAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("looking for ECSS editions online is not available yet");

        /// <summary>Downloads an edition into its sources folder. This is not built yet.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="licenceAccepted">Whether the user accepted the ECSS licence for this download.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        /// <returns>Nothing: it always throws.</returns>
        /// <exception cref="NotSupportedException">Always: downloading is not built yet.</exception>
        public Task<InstalledEdition> FetchAsync(
            EditionId edition, bool licenceAccepted, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("downloading an ECSS edition is not available yet; import a copy of the EARM");

        /// <summary>Copies a file the user already has into the edition's sources folder, replacing an earlier copy.</summary>
        /// <param name="request">The file, its edition and the licence acceptance.</param>
        /// <param name="cancellationToken">Cancels the import, leaving an earlier copy as it was.</param>
        /// <returns>What to record in the manifest.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, or the file is missing, unreadable or not what it is said to be.
        /// </exception>
        public async Task<InstalledEdition> ImportAsync(ImportRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            RequireLicence(request);

            if (request.Edition is { } named && !string.Equals(named.Body, BodyName, StringComparison.Ordinal))
            {
                throw new SourceRefusedException($"'{named}' is not an ECSS edition, such as ecss-2026-02-03");
            }

            if (!request.File.Exists)
            {
                throw new SourceRefusedException($"there is no file '{request.File.FullName}'");
            }

            // The copy is hashed and checked rather than the original, so what is checked is what is kept.
            var sources = Directory.CreateDirectory(Path.Combine(this.layout.Root.FullName, SageLayout.SourcesFolder, BodyName));
            var copy = new FileInfo(Path.Combine(sources.FullName, $"{WorkbookFileName}.{Guid.NewGuid():N}.tmp"));

            try
            {
                var hash = await CopyAsync(request.File, copy, cancellationToken);
                var (edition, verified) = this.Identify(request, hash);

                this.reader.Check(copy);
                cancellationToken.ThrowIfCancellationRequested();

                var folder = this.layout.Sources(edition);
                folder.Create();
                File.Move(copy.FullName, Path.Combine(folder.FullName, WorkbookFileName), overwrite: true);

                if (!verified)
                {
                    UnverifiedMessage(this.logger, request.File.Name, edition.ToString(), null);
                }

                return new InstalledEdition
                {
                    Edition = edition.ToString(),
                    LicenceAcceptedOn = DateOnly.FromDateTime(this.clock.GetLocalNow().DateTime),
                    Source = new EditionFile { FileName = request.File.Name, Sha256 = hash, Verified = verified },
                };
            }
            finally
            {
                // Gone already after a successful import; deleting a missing file does nothing.
                File.Delete(copy.FullName);
            }
        }

        /// <summary>
        /// Imports the Word files of standards beside the EARM of an installed edition: one file, or a package with files.
        /// They add what the EARM does not have.
        /// </summary>
        /// <param name="request">The file, the edition it is for and the licence acceptance.</param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the import, leaving earlier documents as they were.</param>
        /// <returns>What was imported, and what was not and why.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, no edition is named, its knowledge is not generated, or nothing can be imported.
        /// </exception>
        public async Task<DocumentsImport> ImportDocumentsAsync(
            ImportRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            RequireLicence(request);

            if (request.Edition is not { } edition)
            {
                throw new SourceRefusedException("name the edition the Word files are for, such as ecss-2026-02-03");
            }

            if (!this.layout.Standards(edition).Exists)
            {
                throw new SourceRefusedException(
                    $"the knowledge of {edition} is not generated, so there is nothing to compare the Word files with; generate it first");
            }

            var standards = GeneratedFiles.Standards(this.layout, edition).Standards
                .Select(standard => StandardDesignation.Parse(standard.Designation)).ToList();

            return await this.wordFiles.ImportAsync(request.File, edition, standards, progress, cancellationToken);
        }

        /// <summary>Refuses an import without the licence.</summary>
        /// <param name="request">The import.</param>
        /// <exception cref="SourceRefusedException">The licence is not accepted.</exception>
        private static void RequireLicence(ImportRequest request)
        {
            if (!request.LicenceAccepted)
            {
                throw new SourceRefusedException(
                    "the ECSS licence agreement must be accepted before anything of ECSS is imported; read it at "
                    + "https://ecss.nl/license-agreement-disclaimer/");
            }
        }

        /// <summary>Copies a file and computes the hash of what was copied.</summary>
        /// <param name="source">The file.</param>
        /// <param name="target">The copy.</param>
        /// <param name="cancellationToken">Cancels the copy.</param>
        /// <returns>The SHA-256, in lower-case hexadecimal.</returns>
        private static async Task<string> CopyAsync(FileInfo source, FileInfo target, CancellationToken cancellationToken)
        {
            await using var input = new FileStream(
                source.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            await using var output = new FileStream(target.FullName, FileMode.CreateNew, FileAccess.ReadWrite);

            await input.CopyToAsync(output, cancellationToken);
            output.Position = 0;

            return Convert.ToHexStringLower(await SHA256.HashDataAsync(output, cancellationToken));
        }

        /// <summary>Settles which edition a file is.</summary>
        /// <param name="request">The import.</param>
        /// <param name="hash">The hash of the file.</param>
        /// <returns>The edition, and whether the file is the published one.</returns>
        /// <exception cref="SourceRefusedException">
        /// The file is unknown and no edition was named, or the file and the edition named do not match.
        /// </exception>
        private (EditionId Edition, bool Verified) Identify(ImportRequest request, string hash)
        {
            if (this.catalog.FindByHash(hash) is { } known)
            {
                return request.Edition is null || request.Edition == known.Edition
                    ? (known.Edition, true)
                    : throw new SourceRefusedException(
                        $"'{request.File.Name}' is edition {known.Edition}, not {request.Edition}");
            }

            if (request.Edition is not { } edition)
            {
                throw new SourceRefusedException(
                    $"'{request.File.Name}' is not an export Standards Sage knows; name its edition by the date of the "
                    + "export, such as ecss-2026-02-03");
            }

            // Another file under a known date would answer as an edition it is not.
            return this.catalog.FindByEdition(edition) is null
                ? (edition, false)
                : throw new SourceRefusedException(
                    $"'{request.File.Name}' differs from the export ECSS published as {edition}; if it is another export, "
                    + "name the edition by its own date");
        }
    }
}
