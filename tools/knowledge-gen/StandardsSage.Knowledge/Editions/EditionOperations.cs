// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Editions
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;

    using StandardsSage.Knowledge.Generation;
    using StandardsSage.Knowledge.Layout;
    using StandardsSage.Knowledge.Progress;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Records;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Changes the installed editions, one operation at a time.
    /// </summary>
    public sealed class EditionOperations : IEditionOperations
    {
        /// <summary>The compiled message of an edition that was recorded (event 1, information).</summary>
        private static readonly Action<ILogger, string, string, Exception?> RecordedMessage =
            LoggerMessage.Define<string, string>(
                LogLevel.Information, new EventId(1, "Recorded"), "Recorded {Edition}, imported from '{FileName}'");

        /// <summary>The compiled message of an edition that was removed (event 2, information).</summary>
        private static readonly Action<ILogger, string, Exception?> RemovedMessage =
            LoggerMessage.Define<string>(LogLevel.Information, new EventId(2, "Removed"), "Removed {Edition}");

        /// <summary>Lets one operation run at a time.</summary>
        private readonly IEditionOperationLock operationLock;

        /// <summary>Import the files, one for each body.</summary>
        private readonly IReadOnlyList<IStandardsSource> sources;

        /// <summary>Generates the knowledge.</summary>
        private readonly ISageBuilder builder;

        /// <summary>Records what is installed.</summary>
        private readonly IEditionManifestStore manifests;

        /// <summary>Says where the files of an edition are.</summary>
        private readonly ISageLayout layout;

        /// <summary>Takes the messages.</summary>
        private readonly ILogger<EditionOperations> logger;

        /// <summary>Initializes a new instance of the <see cref="EditionOperations"/> class.</summary>
        /// <param name="operationLock">Lets one operation run at a time.</param>
        /// <param name="sources">Import the files, one for each body.</param>
        /// <param name="builder">Generates the knowledge.</param>
        /// <param name="manifests">Records what is installed.</param>
        /// <param name="layout">Says where the files of an edition are.</param>
        /// <param name="logger">Takes the messages.</param>
        public EditionOperations(
            IEditionOperationLock operationLock,
            IEnumerable<IStandardsSource> sources,
            ISageBuilder builder,
            IEditionManifestStore manifests,
            ISageLayout layout,
            ILogger<EditionOperations> logger)
        {
            ArgumentNullException.ThrowIfNull(operationLock);
            ArgumentNullException.ThrowIfNull(sources);
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(manifests);
            ArgumentNullException.ThrowIfNull(layout);
            ArgumentNullException.ThrowIfNull(logger);

            this.operationLock = operationLock;
            this.sources = [.. sources];
            this.builder = builder;
            this.manifests = manifests;
            this.layout = layout;
            this.logger = logger;
        }

        /// <summary>
        /// Imports an edition, generates its knowledge, and makes it the default. An edition that was not
        /// installed before is recorded only once it is generated, so nobody gets answers from half of one.
        /// </summary>
        /// <param name="request">The file and the licence acceptance.</param>
        /// <param name="makeDefault">
        /// Whether it becomes the default of its body. The first edition of a body always does.
        /// </param>
        /// <param name="progress">Told of the import and of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>
        /// What was done. When the generation was refused, the default is what it was, and the imported file
        /// stays, to be replaced by the next try.
        /// </returns>
        /// <exception cref="SourceRefusedException">The file cannot be imported.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        public async Task<EditionSetup> InstallAsync(
            ImportRequest request,
            bool makeDefault = true,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            return await this.SetUpAsync(
                await this.SourceOf(request.Edition).ImportAsync(request, cancellationToken), makeDefault, progress, cancellationToken);
        }

        /// <summary>
        /// Downloads an edition, generates its knowledge, and makes it the default, as
        /// <see cref="InstallAsync(ImportRequest, bool, IProgress{KnowledgeProgress}?, CancellationToken)"/> does with a file.
        /// </summary>
        /// <param name="request">The edition and the licence acceptance.</param>
        /// <param name="makeDefault">
        /// Whether it becomes the default of its body. The first edition of a body always does.
        /// </param>
        /// <param name="progress">Told of the download and of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was done.</returns>
        /// <exception cref="SourceRefusedException">The edition cannot be downloaded.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        public async Task<EditionSetup> InstallAsync(
            FetchRequest request,
            bool makeDefault = true,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            return await this.SetUpAsync(
                await this.SourceOf(request.Edition).FetchAsync(request, progress, cancellationToken), makeDefault, progress, cancellationToken);
        }

        /// <summary>Downloads an edition and records it, without generating its knowledge.</summary>
        /// <param name="request">The edition and the licence acceptance.</param>
        /// <param name="progress">Told of the download.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was recorded.</returns>
        /// <exception cref="SourceRefusedException">The edition cannot be downloaded.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        public async Task<InstalledEdition> FetchAsync(
            FetchRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            var installed = await this.SourceOf(request.Edition).FetchAsync(request, progress, cancellationToken);
            this.Record(installed);

            return installed;
        }

        /// <summary>Imports an edition and records it, without generating its knowledge.</summary>
        /// <param name="request">The file and the licence acceptance.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was recorded.</returns>
        /// <exception cref="SourceRefusedException">The file cannot be imported.</exception>
        /// <exception cref="EditionOperationException">Another operation is under way.</exception>
        public async Task<InstalledEdition> ImportAsync(ImportRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            var installed = await this.SourceOf(request.Edition).ImportAsync(request, cancellationToken);
            this.Record(installed);

            return installed;
        }

        /// <summary>
        /// Imports documents of standards into an installed edition, such as the Word files of ECSS, generates its
        /// knowledge with them, and reports how well they fit its requirements.
        /// </summary>
        /// <param name="request">
        /// The file or package, the licence acceptance, and the edition; <c>null</c> for the default one.
        /// </param>
        /// <param name="progress">Told of each file.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was imported, and how well every document of the edition fits.</returns>
        /// <exception cref="SourceRefusedException">Nothing can be imported.</exception>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, its knowledge cannot be generated, or another operation is under way.
        /// </exception>
        public async Task<DocumentsSetup> ImportDocumentsAsync(
            ImportRequest request, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            var source = this.SourceOf(request.Edition);
            var edition = request.Edition ?? this.manifests.Read().DefaultOf(source.Body)
                ?? throw new EditionOperationException("no edition is installed, so there is nothing to add documents to; install one first");
            this.RequireInstalled(edition);

            var import = await source.ImportDocumentsAsync(request with { Edition = edition }, progress, cancellationToken);
            var manifest = this.manifests.Read();
            this.manifests.Write(manifest.WithEdition(
                manifest.Editions.Single(installed => installed.Edition == edition.ToString()).WithDocuments(import.Imported)));

            var build = await this.builder.BuildAsync(edition, artifact: null, progress, cancellationToken);

            if (build.Refusal is { } refusal)
            {
                throw new EditionOperationException($"the documents are imported, but the knowledge could not be generated with them: {refusal.Reason}");
            }

            // What there is then is from before the import.
            if (build.Artifacts.FirstOrDefault(each => each.Result.Outcome == GenerationOutcome.Skipped) is { } skipped)
            {
                throw new EditionOperationException(
                    $"the documents are imported, but the knowledge could not be generated with them: {skipped.Result.Reason}");
            }

            return new DocumentsSetup(edition, import, GeneratedFiles.Read(
                this.layout.WordReport(edition),
                RecordsJsonContext.Default.WordReport,
                report => report.SchemaVersion == WordReport.CurrentSchemaVersion));
        }

        /// <summary>Generates the knowledge of installed editions.</summary>
        /// <param name="edition">The edition; <c>null</c> for every installed one.</param>
        /// <param name="artifact">Only this artifact; <c>null</c> for every one.</param>
        /// <param name="progress">Told of each artifact.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>What was done for each edition. It stops at the first that is refused.</returns>
        /// <exception cref="ArgumentException">Nothing generates <paramref name="artifact"/>.</exception>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, or none is, or another operation is under way.
        /// </exception>
        public async Task<IReadOnlyList<SageBuild>> GenerateAsync(
            EditionId? edition = null,
            string? artifact = null,
            IProgress<KnowledgeProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            if (edition is not null)
            {
                this.RequireInstalled(edition);
            }

            var editions = edition is null ? this.manifests.Read().GetIds() : [edition];

            if (editions.Count == 0)
            {
                throw new EditionOperationException("no edition is installed, so there is nothing to generate");
            }

            var builds = new List<SageBuild>();

            foreach (var each in editions)
            {
                builds.Add(await this.builder.BuildAsync(each, artifact, progress, cancellationToken));

                if (builds[^1].Refusal is not null)
                {
                    break;
                }
            }

            return builds;
        }

        /// <summary>Makes an installed edition the default of its body.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <returns>The default now and before.</returns>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, or another operation is under way.
        /// </exception>
        public async Task<EditionSelection> UseAsync(EditionId edition, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            this.RequireInstalled(edition);

            var manifest = this.manifests.Read();
            var selection = new EditionSelection(edition, manifest.DefaultOf(edition.Body)!);

            if (selection.Changed)
            {
                this.manifests.Write(manifest.WithDefault(edition));
            }

            return selection;
        }

        /// <summary>Deletes an edition: its record, its knowledge and the imported file.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="force">Whether to remove it when it is the only one of its body.</param>
        /// <param name="cancellationToken">Cancels the operation before anything is deleted.</param>
        /// <returns>A task that ends when it is gone.</returns>
        /// <exception cref="EditionOperationException">
        /// The edition is not installed, is the default while there are others, is the only one and
        /// <paramref name="force"/> is not set, or another operation is under way.
        /// </exception>
        public async Task RemoveAsync(EditionId edition, bool force = false, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(edition);

            using var held = await this.operationLock.AcquireAsync(cancellationToken);

            this.RequireInstalled(edition);

            var manifest = this.manifests.Read();
            var isOnlyOne = manifest.GetIds().Count(id => id.Body == edition.Body) == 1;

            if (isOnlyOne && !force)
            {
                throw new EditionOperationException(
                    $"{edition} is the only installed edition of {edition.Body.ToUpperInvariant()}, and without it there is nothing "
                    + "to answer from; force the removal to remove it anyway");
            }

            if (!isOnlyOne && manifest.DefaultOf(edition.Body) == edition)
            {
                throw new EditionOperationException(
                    $"{edition} is the default edition; make another one the default before removing it");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // The record first, so nobody gets answers from an edition that is half gone.
            this.manifests.Write(manifest.Without(edition));

            foreach (var folder in new[] { this.layout.Knowledge(edition), this.layout.Sources(edition) })
            {
                Delete(folder, edition);
            }

            RemovedMessage(this.logger, edition.ToString(), null);
        }

        /// <summary>Deletes a folder of an edition that is no longer recorded.</summary>
        /// <param name="folder">The folder.</param>
        /// <param name="edition">The edition.</param>
        /// <exception cref="EditionOperationException">It cannot be deleted.</exception>
        private static void Delete(DirectoryInfo folder, EditionId edition)
        {
            try
            {
                folder.Delete(recursive: true);
            }
            catch (DirectoryNotFoundException)
            {
                // There is nothing to delete, as for an edition that was never generated.
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new EditionOperationException(
                    $"{edition} is no longer installed, but not all of its files could be deleted; delete the folder "
                    + $"'{folder.FullName}' yourself: {exception.Message}",
                    exception);
            }
        }

        /// <summary>Generates the knowledge of an edition whose file is in place, records it, and makes it the default.</summary>
        /// <param name="installed">The edition.</param>
        /// <param name="makeDefault">Whether it becomes the default.</param>
        /// <param name="progress">Told of each artifact.</param>
        /// <param name="cancellationToken">Cancels the generation.</param>
        /// <returns>What was done.</returns>
        private async Task<EditionSetup> SetUpAsync(
            InstalledEdition installed, bool makeDefault, IProgress<KnowledgeProgress>? progress, CancellationToken cancellationToken)
        {
            var edition = EditionId.Parse(installed.Edition);
            var isNew = !this.IsInstalled(edition);

            if (!isNew)
            {
                // Its file is replaced already, so the record follows whatever the generation does.
                this.Record(installed);
            }

            progress?.Report(new KnowledgeProgress(
                KnowledgeProgress.Generate, installed.Edition, 0, this.builder.Artifacts.Count, "generating"));

            var build = await this.builder.BuildAsync(edition, progress: progress, cancellationToken: cancellationToken);

            if (build.Refusal is null)
            {
                if (isNew)
                {
                    this.Record(installed);
                }

                if (makeDefault)
                {
                    this.manifests.Write(this.manifests.Read().WithDefault(edition));
                }
            }

            return new EditionSetup(
                installed, build, this.IsInstalled(edition), this.manifests.Read().DefaultOf(edition.Body) == edition);
        }

        /// <summary>Whether an edition is recorded as installed.</summary>
        /// <param name="edition">The edition.</param>
        /// <returns><c>true</c> when it is.</returns>
        private bool IsInstalled(EditionId edition) => this.manifests.Read().GetIds().Contains(edition);

        /// <summary>Refuses an edition that is not installed.</summary>
        /// <param name="edition">The edition.</param>
        /// <exception cref="EditionOperationException">It is not installed.</exception>
        private void RequireInstalled(EditionId edition)
        {
            var installed = this.manifests.Read().GetIds();

            if (!installed.Contains(edition))
            {
                throw new EditionOperationException(installed.Count == 0
                    ? $"{edition} is not installed, and neither is any other edition"
                    : $"{edition} is not installed; installed: {string.Join(", ", installed)}");
            }
        }

        /// <summary>Records an edition as installed.</summary>
        /// <param name="edition">The edition.</param>
        private void Record(InstalledEdition edition)
        {
            var manifest = this.manifests.Read();
            var earlier = manifest.Editions.FirstOrDefault(installed => installed.Edition == edition.Edition);

            // Its documents are still there when its source is imported again.
            this.manifests.Write(manifest.WithEdition(edition with { Documents = earlier?.Documents }));
            RecordedMessage(this.logger, edition.Edition, edition.Source.FileName, null);
        }

        /// <summary>Finds where the editions of a body come from.</summary>
        /// <param name="edition">An edition, if one is named.</param>
        /// <returns>The source of its body, or the first one when no edition is named.</returns>
        /// <exception cref="SourceRefusedException">There is none for that body.</exception>
        private IStandardsSource SourceOf(EditionId? edition) =>
            this.sources.FirstOrDefault(source => edition is null || source.Body == edition.Body)
            ?? throw new SourceRefusedException(
                $"there is no source for {edition}; the bodies are {string.Join(", ", this.sources.Select(source => source.Body))}");
    }
}
