// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Hosting
{
    using System;
    using System.CommandLine;
    using System.IO;
    using System.Reflection;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using Spectre.Console;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Sources;
    using StandardsSage.Tools.Commands;

    /// <summary>
    /// Runs a command, and turns what goes wrong into one sentence and an exit code.
    /// </summary>
    internal static class CommandHost
    {
        /// <summary>The exit code of a command that was cancelled, as shells give it.</summary>
        private const int Cancelled = 130;

        /// <summary>Runs a command.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="run">What the command does with the services.</param>
        /// <returns>The exit code.</returns>
        public static async Task<int> RunAsync(ParseResult parseResult, Func<IServiceProvider, Task<int>> run)
        {
            ArgumentNullException.ThrowIfNull(parseResult);
            ArgumentNullException.ThrowIfNull(run);

            if (!parseResult.GetValue(GlobalOptions.NoLogo) && !JsonOutput.IsRequested(parseResult) && !ServeCommand.Runs(parseResult))
            {
                AnsiConsole.MarkupLine($"[blue]standards-sage[/] [grey]{Assembly.GetExecutingAssembly().GetName().Version}[/]");
            }

            try
            {
                await using var services = SageServices.Build(parseResult);

                return await run(services);
            }
            catch (OperationCanceledException)
            {
                await FailAsync(parseResult, "cancelled");

                return Cancelled;
            }
            catch (SourceRefusedException exception) when (!parseResult.GetValue(EditionOptions.AcceptLicence))
            {
                await FailAsync(parseResult, exception.Message, "If you accept it, run the command again with --accept-licence.");

                return 1;
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                // Its message is written for the user, or names the file. A stack trace would bury that.
                await FailAsync(parseResult, MessageOf(exception));

                return 1;
            }
        }

        /// <summary>Gets the message of a failure, for a user.</summary>
        /// <param name="exception">The failure.</param>
        /// <returns>The message, without the name of the C# parameter that .NET adds to it.</returns>
        private static string MessageOf(Exception exception) => exception is ArgumentException { ParamName: { } parameter }
            ? exception.Message.Replace($" (Parameter '{parameter}')", string.Empty, StringComparison.Ordinal)
            : exception.Message;

        /// <summary>Whether a failure is one the user can do something about.</summary>
        /// <param name="exception">The failure.</param>
        /// <returns><c>false</c> for a fault of the program, whose stack trace is wanted.</returns>
        private static bool IsExpected(Exception exception) => exception
            is SourceRefusedException
            or EditionOperationException
            or KnowledgeUnreadableException
            or InvalidOperationException
            or ArgumentException
            or InvalidDataException
            or IOException
            or UnauthorizedAccessException;

        /// <summary>Says that a command failed.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="message">Why.</param>
        /// <param name="hint">What to do about it, if that is not in the message.</param>
        /// <returns>A task that ends when it is said.</returns>
        private static async Task FailAsync(ParseResult parseResult, string message, string? hint = null)
        {
            var sentence = char.ToUpperInvariant(message[0]) + message[1..];

            if (JsonOutput.IsRequested(parseResult))
            {
                await JsonOutput.WriteErrorAsync(hint is null ? sentence : $"{sentence} {hint}");

                return;
            }

            if (ServeCommand.Runs(parseResult))
            {
                await Console.Error.WriteLineAsync(sentence);

                return;
            }

            AnsiConsole.MarkupLine($"[red]{Markup.Escape(sentence)}[/]");

            if (hint is not null)
            {
                AnsiConsole.MarkupLine($"[grey]{Markup.Escape(hint)}[/]");
            }
        }
    }
}
