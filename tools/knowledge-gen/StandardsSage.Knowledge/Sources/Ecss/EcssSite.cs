// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Sources.Ecss
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;

    using Polly;

    using StandardsSage.Knowledge.Progress;

    /// <summary>
    /// The website of ECSS: the page that lists the EARM exports, and the files themselves. This is the only part of the
    /// knowledge services that uses the network, and only when it is asked to.
    /// </summary>
    public sealed class EcssSite
    {
        /// <summary>The name of the HTTP client.</summary>
        public const string ClientName = "ecss";

        /// <summary>The most a file can hold. An export is less than 10 MB.</summary>
        public const long MaximumSize = 200 * Megabyte;

        /// <summary>The bytes of a megabyte.</summary>
        private const int Megabyte = 1024 * 1024;

        /// <summary>The bytes of a unit of progress.</summary>
        private const int Kilobyte = 1024;

        /// <summary>How many bytes there are between two reports.</summary>
        private const int ReportEvery = 256 * Kilobyte;

        /// <summary>Makes the HTTP client, for each request again: the server runs for days.</summary>
        private readonly IHttpClientFactory clients;

        /// <summary>How long a download can stand still.</summary>
        private readonly TimeSpan stall;

        /// <summary>Initializes a new instance of the <see cref="EcssSite"/> class.</summary>
        /// <param name="clients">Makes the HTTP client.</param>
        /// <param name="options">Says how long a download can stand still.</param>
        public EcssSite(IHttpClientFactory clients, SageKnowledgeOptions options)
        {
            ArgumentNullException.ThrowIfNull(clients);
            ArgumentNullException.ThrowIfNull(options);

            this.clients = clients;
            this.stall = options.DownloadStall;
        }

        /// <summary>Gets the page that lists the exports.</summary>
        public static Uri Page { get; } = new("https://ecss.nl/earm/");

        /// <summary>Reads which exports the page lists.</summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The links, in the order of the page.</returns>
        /// <exception cref="SourceRefusedException">The page cannot be read.</exception>
        public async Task<IReadOnlyList<EarmLink>> ReadLinksAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                using var client = this.clients.CreateClient(ClientName);

                using var response = await client.GetAsync(Page, cancellationToken);
                RequireAnswer(response);

                return EarmLinks.Find(await response.Content.ReadAsStringAsync(cancellationToken), Page);
            }
            catch (Exception exception) when (IsFailure(exception, cancellationToken))
            {
                throw new SourceRefusedException($"{Page} could not be read: {ReasonOf(exception)}", exception);
            }
        }

        /// <summary>Downloads a file.</summary>
        /// <param name="address">Where it is.</param>
        /// <param name="target">Where it goes. It must not be there yet, and stays, unfinished, when the download fails.</param>
        /// <param name="step">What the progress is told of.</param>
        /// <param name="progress">Told how much is there, in kilobytes.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        /// <returns>The SHA-256 of the file, in lower-case hexadecimal.</returns>
        /// <exception cref="SourceRefusedException">The file cannot be downloaded, or is too large to be an export.</exception>
        public async Task<string> DownloadAsync(
            Uri address, FileInfo target, string step, IProgress<KnowledgeProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(address);
            ArgumentNullException.ThrowIfNull(target);

            // The timeouts of the client end when the headers are there.
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                using var client = this.clients.CreateClient(ClientName);
                using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, patience.Token);
                RequireAnswer(response);

                await using var output = new FileStream(target.FullName, FileMode.CreateNew, FileAccess.Write);
                await using var input = await response.Content.ReadAsStreamAsync(patience.Token);

                return await this.CopyAsync(input, output, new Meter(step, response.Content.Headers.ContentLength, progress), patience);
            }
            catch (Exception exception) when (IsFailure(exception, cancellationToken))
            {
                throw new SourceRefusedException(
                    $"{address} could not be downloaded: {ReasonOf(exception)}. You can download it with a browser from {Page} and install that file.",
                    exception);
            }
        }

        /// <summary>Refuses an answer that is no success, or that a redirect took from another site.</summary>
        /// <param name="response">The answer.</param>
        /// <exception cref="HttpRequestException">It is no success.</exception>
        /// <exception cref="InvalidDataException">It comes from another site.</exception>
        private static void RequireAnswer(HttpResponseMessage response)
        {
            response.EnsureSuccessStatusCode();

            if (response.RequestMessage?.RequestUri is { } origin && !EarmLinks.IsOnSite(origin))
            {
                throw new InvalidDataException($"the site refers to {origin.GetLeftPart(UriPartial.Authority)}, which is not the website of ECSS");
            }
        }

        /// <summary>Reads a piece of a file.</summary>
        /// <param name="input">What comes in.</param>
        /// <param name="buffer">Where the piece goes.</param>
        /// <param name="cancellationToken">Cancels the read.</param>
        /// <returns>How many bytes there are; 0 at the end.</returns>
        /// <exception cref="HttpRequestException">
        /// The connection broke. It is an <see cref="IOException"/> until here, as a full disk is, which is no fault of the site.
        /// </exception>
        private static async Task<int> ReadAsync(Stream input, byte[] buffer, CancellationToken cancellationToken)
        {
            try
            {
                return await input.ReadAsync(buffer, cancellationToken);
            }
            catch (IOException exception)
            {
                throw new HttpRequestException(exception.Message, exception);
            }
        }

        /// <summary>Whether a download failed, rather than that the user cancelled it or that the disk is full.</summary>
        /// <param name="exception">What went wrong.</param>
        /// <param name="cancellationToken">Whether the user cancelled.</param>
        /// <returns><c>true</c> when the site, or what is between, is the cause.</returns>
        private static bool IsFailure(Exception exception, CancellationToken cancellationToken) =>
            !cancellationToken.IsCancellationRequested
            && exception is HttpRequestException or ExecutionRejectedException or OperationCanceledException or InvalidDataException;

        /// <summary>Says why a download failed.</summary>
        /// <param name="exception">What went wrong.</param>
        /// <returns>The reason, without a full stop.</returns>
        private static string ReasonOf(Exception exception) => exception switch
        {
            HttpRequestException { StatusCode: { } status } => $"the site answered {(int)status} ({status})",
            OperationCanceledException or ExecutionRejectedException => "the site takes too long to answer",
            _ => exception.Message.TrimEnd('.'),
        };

        /// <summary>Copies a file while it comes in, and computes its hash.</summary>
        /// <param name="input">What comes in.</param>
        /// <param name="output">Where it goes.</param>
        /// <param name="meter">Told how much is there.</param>
        /// <param name="patience">Cancels the copy when nothing comes in for too long.</param>
        /// <returns>The SHA-256, in lower-case hexadecimal.</returns>
        /// <exception cref="InvalidDataException">There is more than an export can hold.</exception>
        private async Task<string> CopyAsync(Stream input, FileStream output, Meter meter, CancellationTokenSource patience)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[80 * Kilobyte];
            var total = 0L;

            while (true)
            {
                patience.CancelAfter(this.stall);
                var count = await ReadAsync(input, buffer, patience.Token);

                if (count == 0)
                {
                    meter.End(total);

                    return Convert.ToHexStringLower(hash.GetHashAndReset());
                }

                total += count;

                if (total > MaximumSize)
                {
                    throw new InvalidDataException($"it is larger than {MaximumSize / Megabyte} MB, so it is no EARM export");
                }

                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), patience.Token);
                meter.Move(total);
            }
        }

        /// <summary>Reports how much of a file is there.</summary>
        /// <param name="step">What the progress is told of.</param>
        /// <param name="size">The size of the file, or <c>null</c> when the site does not say it.</param>
        /// <param name="progress">Told of it.</param>
        private sealed class Meter(string step, long? size, IProgress<KnowledgeProgress>? progress)
        {
            /// <summary>How much there was at the last report.</summary>
            private long reported;

            /// <summary>Reports, unless the last report was just before.</summary>
            /// <param name="total">How many bytes there are.</param>
            public void Move(long total)
            {
                if (total - this.reported >= ReportEvery)
                {
                    this.End(total);
                }
            }

            /// <summary>Reports.</summary>
            /// <param name="total">How many bytes there are.</param>
            public void End(long total)
            {
                this.reported = total;
                progress?.Report(new KnowledgeProgress(
                    KnowledgeProgress.Fetch,
                    step,
                    Units(total),
                    Units(size ?? 0),
                    size is { } all ? $"{Megabytes(total)} of {Megabytes(all)} MB" : $"{Megabytes(total)} MB"));
            }

            /// <summary>Gives a size as a number to count with.</summary>
            /// <param name="bytes">The size.</param>
            /// <returns>The kilobytes, rounded up.</returns>
            private static int Units(long bytes) => (int)Math.Min(int.MaxValue, (bytes + Kilobyte - 1) / Kilobyte);

            /// <summary>Gives a size as a person reads it.</summary>
            /// <param name="bytes">The size.</param>
            /// <returns>The megabytes, with one decimal.</returns>
            private static string Megabytes(long bytes) => ((double)bytes / Megabyte).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
