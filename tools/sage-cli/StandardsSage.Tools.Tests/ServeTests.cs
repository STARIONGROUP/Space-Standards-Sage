// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ModelContextProtocol.Client;

    using NUnit.Framework;

    using StandardsSage.Tools;

    /// <summary>
    /// Starts <c>standards-sage serve</c> as an AI client does: as a process, over its standard input and output.
    /// </summary>
    [TestFixture]
    public class ServeTests
    {
        private static readonly string Program = typeof(Program).Assembly.Location;

        private DirectoryInfo home = null!;

        [SetUp]
        public void SetUp() =>
            this.home = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"standards-sage-serve-{Guid.NewGuid():N}"));

        [TearDown]
        public void TearDown() => this.home.Delete(recursive: true);

        [Test]
        public async Task A_client_can_connect_and_call_a_tool()
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await using var client = await McpClient.CreateAsync(
                new StdioClientTransport(new StdioClientTransportOptions
                {
                    Name = "test",
                    Command = "dotnet",
                    Arguments = [Program, "serve", "--repository-root", this.home.FullName],
                }),
                cancellationToken: limit.Token);

            var tools = await client.ListToolsAsync(cancellationToken: limit.Token);
            var status = await client.CallToolAsync(
                "standardssage_status", new Dictionary<string, object?>(), cancellationToken: limit.Token);

            Assert.Multiple(() =>
            {
                Assert.That(tools, Has.Count.EqualTo(10));
                Assert.That(status.IsError, Is.Not.True);
            });
        }

        [Test]
        public async Task Standard_output_holds_the_messages_of_the_protocol_and_nothing_else()
        {
            // Nothing is installed, so the search is refused, and the refusal is logged.
            var (exitCode, output, error) = await Serve(
                this.home.FullName,
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""",
                """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
                """{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"standardssage_search","arguments":{"text":"gizmo"}}}""");
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.Zero);
                Assert.That(lines, Has.Length.EqualTo(2).And.All.StartsWith("{"));
                Assert.That(error, Does.Contain("standardssage_search refused"));
            });
        }

        [Test]
        public async Task A_wrong_home_folder_is_told_on_standard_error_and_standard_output_stays_empty()
        {
            var (exitCode, output, error) = await Serve("not/a/full/path");

            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.EqualTo(1));
                Assert.That(output, Is.Empty);
                Assert.That(error, Does.Contain("STANDARDS_SAGE_HOME"));
            });
        }

        private static async Task<(int ExitCode, string Output, string Error)> Serve(string home, params string[] messages)
        {
            var start = new ProcessStartInfo("dotnet", [Program, "serve"])
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.Environment["STANDARDS_SAGE_HOME"] = home;

            using var process = Process.Start(start)!;
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            var output = new List<string>();

            foreach (var message in messages)
            {
                await process.StandardInput.WriteLineAsync(message);
                await process.StandardInput.FlushAsync(limit.Token);

                // A request is answered before the next message is sent; a notification is not answered.
                while (message.Contains("\"id\"", StringComparison.Ordinal))
                {
                    var line = await process.StandardOutput.ReadLineAsync(limit.Token) ?? string.Empty;
                    output.Add(line);

                    if (line.StartsWith('{') || line.Length == 0)
                    {
                        break;
                    }
                }
            }

            // The end of the input ends the server.
            process.StandardInput.Close();
            output.Add(await process.StandardOutput.ReadToEndAsync(limit.Token));
            await process.WaitForExitAsync(limit.Token);

            return (process.ExitCode, string.Join('\n', output).Trim(), await error);
        }
    }
}
