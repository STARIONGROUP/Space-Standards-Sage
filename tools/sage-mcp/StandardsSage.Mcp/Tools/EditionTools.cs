// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.ComponentModel;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// The tools about what is installed, and those that change it.
    /// </summary>
    [McpServerToolType]
    public sealed class EditionTools
    {
        /// <summary>Tells what is installed.</summary>
        private readonly ISageQuery query;

        /// <summary>Changes what is installed.</summary>
        private readonly IEditionOperations operations;

        /// <summary>Initializes a new instance of the <see cref="EditionTools"/> class.</summary>
        /// <param name="query">Tells what is installed.</param>
        /// <param name="operations">Changes what is installed.</param>
        public EditionTools(ISageQuery query, IEditionOperations operations)
        {
            ArgumentNullException.ThrowIfNull(query);
            ArgumentNullException.ThrowIfNull(operations);

            this.query = query;
            this.operations = operations;
        }

        /// <summary>Tells what is installed.</summary>
        /// <returns>The editions, as JSON.</returns>
        [McpServerTool(Name = "standardssage_status", Title = "What is installed", ReadOnly = true, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Lists the installed editions of the standards: which one answers by default, the file each came from, and what was "
            + "generated for it. Without any edition the other tools cannot answer: tell the user, and offer standardssage_install.")]
        public string Status() => Answer.Plain(this.query.Status);

        /// <summary>Installs an edition.</summary>
        /// <param name="file">The file.</param>
        /// <param name="acceptLicence">Whether the user accepts the licence.</param>
        /// <param name="edition">The edition the file holds.</param>
        /// <param name="makeDefault">Whether it becomes the default.</param>
        /// <param name="context">The call, to send progress to; not an argument.</param>
        /// <param name="cancellationToken">Cancels the call; not an argument.</param>
        /// <returns>What was installed, as JSON.</returns>
        [McpServerTool(Name = "standardssage_install", Title = "Install an edition", ReadOnly = false, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Installs an edition of the standards from a file the user has: for ECSS the EARM workbook (.xlsx) from "
            + "https://ecss.nl/earm/. It copies the file, generates the knowledge the other tools answer from, and makes the "
            + "edition the default. Only when the user asks for it. It takes about ten seconds and reports progress. Installing an "
            + "edition again replaces it.")]
        public Task<string> Install(
            [Description("The full path of the file.")] string file,
            [Description(
                "Whether the user accepts the licence of the standards, for ECSS https://ecss.nl/license-agreement-disclaimer/. "
                + "Ask the user each time, and give true only when they said yes.")] bool acceptLicence,
            [Description("The edition the file holds, such as ecss-2026-02-03. Only needed when the file is not recognised.")] string? edition = null,
            [Description("Whether it becomes the edition that answers when none is named.")] bool makeDefault = true,
            RequestContext<CallToolRequestParams>? context = null,
            CancellationToken cancellationToken = default) =>
            Answer.OfAsync(async () =>
            {
                var request = new ImportRequest
                {
                    File = FullPath(file),
                    Edition = string.IsNullOrWhiteSpace(edition) ? null : EditionId.Parse(edition.Trim()),
                    LicenceAccepted = acceptLicence,
                };

                await using var progress = new ProgressForwarder(
                    Sender(context, cancellationToken), "installing, after any other change of the editions");
                var setup = await this.operations.InstallAsync(request, makeDefault, progress, cancellationToken);

                if (setup.Build.Refusal is { } refusal)
                {
                    var state = setup.IsInstalled
                        ? "The edition was installed before, and its knowledge can now be out of date."
                        : "The edition is not installed.";

                    throw new McpException(
                        $"The {refusal.Artifact} of {setup.Edition.Edition} could not be generated: {refusal.Reason}. {state}");
                }

                return new InstallAnswer(setup.Edition, setup.IsDefault);
            });

        /// <summary>Makes an installed edition the default.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="cancellationToken">Cancels the call; not an argument.</param>
        /// <returns>The default now and before, as JSON.</returns>
        [McpServerTool(Name = "standardssage_use", Title = "Choose the default edition", ReadOnly = false, Idempotent = true, OpenWorld = false, Destructive = false)]
        [Description(
            "Makes an installed edition the one that answers when none is named, for every client on this machine that uses the same "
            + "home folder. Only when the user asks to switch: for one question, give that tool the 'edition' instead.")]
        public Task<string> Use(
            [Description("The installed edition, such as ecss-2026-02-03.")] string edition,
            CancellationToken cancellationToken = default) =>
            Answer.OfAsync(async () =>
            {
                var selection = await this.operations.UseAsync(EditionId.Parse(edition?.Trim()), cancellationToken);

                return new UseAnswer(selection.Edition.ToString(), selection.Previous.ToString());
            });

        /// <summary>Deletes an edition.</summary>
        /// <param name="edition">The edition.</param>
        /// <param name="force">Whether to remove it when it is the only one.</param>
        /// <param name="cancellationToken">Cancels the call; not an argument.</param>
        /// <returns>What was removed, as JSON.</returns>
        [McpServerTool(Name = "standardssage_remove", Title = "Remove an edition", ReadOnly = false, Idempotent = false, OpenWorld = false, Destructive = true)]
        [Description(
            "Deletes an installed edition from this machine: its generated knowledge and the copies of the files it was imported "
            + "from. There is no undo, so only when the user asks to remove that edition: name it, and have them confirm first. The "
            + "default edition cannot be removed while there are others; switch with standardssage_use first.")]
        public Task<string> Remove(
            [Description("The installed edition to delete, such as ecss-2025-11-01.")] string edition,
            [Description("Remove it even when it is the only one, which leaves nothing to answer from. Only when the user confirmed that too.")] bool force = false,
            CancellationToken cancellationToken = default) =>
            Answer.OfAsync(async () =>
            {
                var removed = EditionId.Parse(edition?.Trim());
                await this.operations.RemoveAsync(removed, force, cancellationToken);

                return new RemoveAnswer(removed.ToString());
            });

        /// <summary>Reads the path of a file.</summary>
        /// <param name="file">The path.</param>
        /// <returns>The file.</returns>
        /// <exception cref="McpException">It is not a full path: the server runs in a folder the user does not know.</exception>
        private static FileInfo FullPath(string file) => Path.IsPathFullyQualified(file)
            ? new FileInfo(file)
            : throw new McpException($"'{file}' is not a full path. Give the whole path of the file.");

        /// <summary>Makes what sends progress to the client.</summary>
        /// <param name="context">The call.</param>
        /// <param name="cancellationToken">Cancels the call.</param>
        /// <returns>What sends it, or <c>null</c> when the client asked for none.</returns>
        private static Func<ProgressNotificationValue, Task>? Sender(
            RequestContext<CallToolRequestParams>? context, CancellationToken cancellationToken) =>
            context?.Params?.ProgressToken is { } token
                ? value => context.Server.NotifyProgressAsync(token, value, cancellationToken: cancellationToken)
                : null;
    }
}
