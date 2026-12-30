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
                "'{FileName}' is not an export Standards Sage knows, so {Edition} is not verified");

        /// <summary>Where the sources go.</summary>
        private readonly ISageLayout layout;

        /// <summary>The known exports.</summary>
        private readonly EcssCatalog catalog;

        /// <summary>Downloads the exports.</summary>
        private readonly EcssSite site;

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
        /// <param name="site">Downloads the exports.</param>
        /// <param name="reader">Checks the workbook.</param>
        /// <param name="wordFiles">Imports the Word files.</param>
        /// <param name="clock">Gives the date of the licence acceptance.</param>
        /// <param name="logger">Takes the warning about an unknown export.</param>
        public EcssSource(
            ISageLayout layout,
            EcssCatalog catalog,
            EcssSite site,
            IEarmReader reader,
            WordImporter wordFiles,
            TimeProvider clock,
            ILogger<EcssSource> logger)
        {
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(catalog);
            ArgumentNullException.ThrowIfNull(site);
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(wordFiles);
            ArgumentNullException.ThrowIfNull(clock);
            ArgumentNullException.ThrowIfNull(logger);

            this.layout = layout;
            this.catalog = catalog;
            this.site = site;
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

        /// <summary>
        /// Tells which editions ECSS offers: the known exports, and what its EARM page lists that is newer. This uses the network.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The editions. When the page cannot be read or understood, a warning says so.</returns>
        public async Task<EditionOffers> DiscoverAsync(CancellationToken cancellationToken = default)
        {
            var known = this.catalog.Entries.Select(entry => new EditionOffer(
                entry.Edition, EarmLinks.FileNameOf(entry.Address), entry.Address, Verified: true)).ToList();
            var latest = this.catalog.Newest?.Edition.Date ?? DateOnly.MinValue;

            try
            {
                var links = await this.site.ReadLinksAsync(cancellationToken);
                var newer = links.Where(link => link.IsExpected && link.Edition?.Date > latest).DistinctBy(link => link.Edition)
                    .Select(link => new EditionOffer(link.Edition!, link.FileName, link.Address, Verified: false)).ToList();
                var unclear = Unclear(links, [.. known, .. newer], latest);
                var warnings = new List<string>();

                if (!links.Any(link => link.IsExpected))
                {
                    warnings.Add($"{EcssSite.Page} lists no EARM export that Standards Sage recognises, so there can be newer editions. Look at the page.");
                }

                if (unclear.Count > 0)
                {
                    warnings.Add(
                        $"{EcssSite.Page} also lists {string.Join(", ", unclear)}, which can be a newer edition. Standards Sage does not offer "
                        + "it, since its address, its name or the date in it is not as expected. Look at the page.");
                }

                return new EditionOffers([.. newer.Concat(known).OrderByDescending(offer => offer.Edition.Date)], warnings);
            }
            catch (SourceRefusedException exception)
            {
                return new EditionOffers(
                    [.. known.OrderByDescending(offer => offer.Edition.Date)],
                    [$"{exception.Message}. These are the editions Standards Sage knows; there can be newer ones."]);
            }
        }

        /// <summary>
        /// Downloads an edition into its sources folder, replacing an earlier copy. This uses the network. A known export must have
        /// the content it had when it became known. A newer one is not verified.
        /// </summary>
        /// <param name="request">The edition, or none for the newest known export, and the licence acceptance.</param>
        /// <param name="progress">Told how much is there.</param>
        /// <param name="cancellationToken">Cancels the download, leaving an earlier copy as it was.</param>
        /// <returns>What to record in the manifest.</returns>
        /// <exception cref="SourceRefusedException">
        /// The licence was not accepted, the edition is not offered, or what comes in is not what was published or cannot be read.
        /// </exception>
        public async Task<InstalledEdition> FetchAsync(
            FetchRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            RequireLicence(request.LicenceAccepted);
            RequireBody(request.Edition);

            var entry = request.Edition is { } named ? this.catalog.FindByEdition(named) : this.catalog.Newest;
            var (edition, address) = entry is null ? await this.OfferedAsync(request.Edition, cancellationToken) : (entry.Edition, entry.Address);

            return await this.KeepAsync(
                EarmLinks.FileNameOf(address),
                edition,
                async copy =>
                {
                    var hash = await this.site.DownloadAsync(address, copy, edition.ToString(), progress, cancellationToken);

                    return entry is null || entry.Sha256 == hash
                        ? hash
                        : throw new SourceRefusedException(
                            $"what {address} gives is not the export Standards Sage knows as {edition}: it was damaged on the way, or ECSS "
                            + $"replaced it. Try again, or look at {EcssSite.Page}");
                },
                cancellationToken);
        }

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

            RequireLicence(request.LicenceAccepted);
            RequireBody(request.Edition);

            return request.File.Exists
                ? await this.KeepAsync(request.File.Name, request.Edition, copy => CopyAsync(request.File, copy, cancellationToken), cancellationToken)
                : throw new SourceRefusedException($"there is no file '{request.File.FullName}'");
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
            RequireLicence(request.LicenceAccepted);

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

        /// <summary>Refuses an edition of another body.</summary>
        /// <param name="edition">The edition, if one is named.</param>
        /// <exception cref="SourceRefusedException">It is not of ECSS.</exception>
        private static void RequireBody(EditionId? edition)
        {
            if (edition is not null && !string.Equals(edition.Body, BodyName, StringComparison.Ordinal))
            {
                throw new SourceRefusedException($"'{edition}' is not an ECSS edition, such as ecss-2026-02-03");
            }
        }

        /// <summary>Refuses to go on without the licence.</summary>
        /// <param name="isAccepted">Whether the user accepted it.</param>
        /// <exception cref="SourceRefusedException">The licence is not accepted.</exception>
        private static void RequireLicence(bool isAccepted)
        {
            if (!isAccepted)
            {
                throw new SourceRefusedException(
                    "the ECSS licence agreement must be accepted before anything of ECSS is downloaded or imported; read it at "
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

        /// <summary>
        /// Finds the links that are not offered, but can be a newer edition. The date of an export can be the first of its month,
        /// so one of the month of the newest known export can be newer than that.
        /// </summary>
        /// <param name="links">The links of the page.</param>
        /// <param name="offers">What is offered.</param>
        /// <param name="latest">The date of the newest known export.</param>
        /// <returns>Their addresses.</returns>
        private static List<string> Unclear(IReadOnlyList<EarmLink> links, IReadOnlyList<EditionOffer> offers, DateOnly latest)
        {
            var month = new DateOnly(latest.Year, latest.Month, 1);
            var paths = offers.Select(offer => offer.Address.AbsolutePath).ToHashSet(StringComparer.Ordinal);
            var newer = offers.Where(offer => !offer.Verified).Select(offer => offer.Edition).ToHashSet();

            return
            [
                .. links
                    .Where(link => link.Edition is null || (link.Edition.Date >= month && !newer.Contains(link.Edition)))
                    .Where(link => !paths.Contains(link.Address.AbsolutePath))
                    .Select(link => link.Address.AbsoluteUri),
            ];
        }

        /// <summary>Finds an edition that is not a known export.</summary>
        /// <param name="edition">The edition, or <c>null</c> when none is named and none is known.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The edition, and where its file is.</returns>
        /// <exception cref="SourceRefusedException">ECSS does not offer it, or cannot be asked.</exception>
        private async Task<(EditionId Edition, Uri Address)> OfferedAsync(EditionId? edition, CancellationToken cancellationToken)
        {
            var (offers, warnings) = await this.DiscoverAsync(cancellationToken);
            var offered = string.Join(", ", offers.Select(offer => offer.Edition));

            return offers.FirstOrDefault(offer => offer.Edition == edition) is { } offer
                ? (offer.Edition, offer.Address)
                : throw new SourceRefusedException(string.Join(
                    ' ',
                    [edition is null ? $"no edition is named; offered: {offered}." : $"ECSS does not offer {edition}; offered: {offered}.", .. warnings]));
        }

        /// <summary>
        /// Puts a file in the sources folder of its edition. The copy is hashed and checked rather than the original, so what is
        /// checked is what is kept.
        /// </summary>
        /// <param name="fileName">The name the file has where it comes from.</param>
        /// <param name="named">The edition it is said to be, or <c>null</c> when none is named.</param>
        /// <param name="copyAsync">Makes the copy, and gives its SHA-256.</param>
        /// <param name="cancellationToken">Cancels this, leaving an earlier copy as it was.</param>
        /// <returns>What to record in the manifest.</returns>
        /// <exception cref="SourceRefusedException">The file is unreadable, or not what it is said to be.</exception>
        private async Task<InstalledEdition> KeepAsync(
            string fileName, EditionId? named, Func<FileInfo, Task<string>> copyAsync, CancellationToken cancellationToken)
        {
            var sources = Directory.CreateDirectory(Path.Combine(this.layout.Root.FullName, SageLayout.SourcesFolder, BodyName));
            var copy = new FileInfo(Path.Combine(sources.FullName, $"{WorkbookFileName}.{Guid.NewGuid():N}.tmp"));

            try
            {
                var hash = await copyAsync(copy);
                var (edition, verified) = this.Identify(fileName, named, hash);

                this.reader.Check(copy);
                cancellationToken.ThrowIfCancellationRequested();

                var folder = this.layout.Sources(edition);
                folder.Create();
                File.Move(copy.FullName, Path.Combine(folder.FullName, WorkbookFileName), overwrite: true);

                if (!verified)
                {
                    UnverifiedMessage(this.logger, fileName, edition.ToString(), null);
                }

                return new InstalledEdition
                {
                    Edition = edition.ToString(),
                    LicenceAcceptedOn = DateOnly.FromDateTime(this.clock.GetLocalNow().DateTime),
                    Source = new EditionFile { FileName = fileName, Sha256 = hash, Verified = verified },
                };
            }
            finally
            {
                // Gone already when it was kept; deleting a missing file does nothing.
                File.Delete(copy.FullName);
            }
        }

        /// <summary>Settles which edition a file is.</summary>
        /// <param name="fileName">The name of the file.</param>
        /// <param name="named">The edition it is said to be, or <c>null</c> when none is named.</param>
        /// <param name="hash">The hash of the file.</param>
        /// <returns>The edition, and whether the file is the published one.</returns>
        /// <exception cref="SourceRefusedException">
        /// The file is unknown and no edition was named, or the file and the edition named do not match.
        /// </exception>
        private (EditionId Edition, bool Verified) Identify(string fileName, EditionId? named, string hash)
        {
            if (this.catalog.FindByHash(hash) is { } known)
            {
                return named is null || named == known.Edition
                    ? (known.Edition, true)
                    : throw new SourceRefusedException(
                        $"'{fileName}' is edition {known.Edition}, not {named}");
            }

            if (named is not { } edition)
            {
                throw new SourceRefusedException(
                    $"'{fileName}' is not an export Standards Sage knows; name its edition by the date of the "
                    + "export, such as ecss-2026-02-03");
            }

            // Another file under a known date would answer as an edition it is not.
            return this.catalog.FindByEdition(edition) is null
                ? (edition, false)
                : throw new SourceRefusedException(
                    $"'{fileName}' differs from the export ECSS published as {edition}; if it is another export, "
                    + "name the edition by its own date");
        }
    }
}
