// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading.Tasks;

    using ModelContextProtocol;

    using StandardsSage.Knowledge.Editions;
    using StandardsSage.Knowledge.Query;
    using StandardsSage.Knowledge.Sources;

    /// <summary>
    /// Makes the answer of a tool: a JSON document, or an error that tells the model what to do about it.
    /// </summary>
    internal static class Answer
    {
        /// <summary>How an edition gets on this machine.</summary>
        public const string InstallHint =
            "To install an edition of ECSS, ask the user to accept its licence, then call standardssage_install: without a file it "
            + "downloads the EARM workbook of https://ecss.nl/earm/, and with one it takes the copy the user has.";

        /// <summary>Gives the result of a question, as the same JSON <c>standards-sage query --json</c> prints.</summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="question">Asks the question.</param>
        /// <returns>The JSON. What is not found is an answer too, with suggestions.</returns>
        /// <exception cref="McpException">There is no such edition, or the question cannot be answered.</exception>
        public static string Of<T>(Func<QueryResult<T>> question)
            where T : class
        {
            var result = Ask(question);

            return result.Miss is { Reason: MissReason.Edition } miss
                ? throw new McpException($"{miss.Message} {InstallHint}")
                : Render(result, QueryJsonContext.Readable.Options);
        }

        /// <summary>Gives something else that the knowledge base answers.</summary>
        /// <typeparam name="T">The type of the answer.</typeparam>
        /// <param name="question">Asks for it.</param>
        /// <returns>The JSON.</returns>
        /// <exception cref="McpException">It cannot be answered.</exception>
        public static string Plain<T>(Func<T> question) => Render(Ask(question), QueryJsonContext.Readable.Options);

        /// <summary>Gives the result of an operation.</summary>
        /// <typeparam name="T">The type of the result.</typeparam>
        /// <param name="operation">Runs the operation.</param>
        /// <returns>The JSON.</returns>
        /// <exception cref="McpException">The operation failed in a way the model or the user can act on.</exception>
        public static async Task<string> OfAsync<T>(Func<Task<T>> operation)
        {
            ArgumentNullException.ThrowIfNull(operation);

            try
            {
                return Render(await operation(), McpJsonContext.Readable.Options);
            }
            catch (Exception exception) when (Translate(exception) is { } error)
            {
                throw error;
            }
        }

        /// <summary>Whether an error reports that something is broken, rather than that a question was refused.</summary>
        /// <param name="exception">The error.</param>
        /// <returns><c>true</c> when a file could not be read or written.</returns>
        public static bool IsFailure(McpException exception) => exception.InnerException
            is KnowledgeUnreadableException or IOException or UnauthorizedAccessException;

        /// <summary>Asks a question.</summary>
        /// <typeparam name="T">The type of the answer.</typeparam>
        /// <param name="question">Asks it.</param>
        /// <returns>The answer.</returns>
        /// <exception cref="McpException">It cannot be answered.</exception>
        private static T Ask<T>(Func<T> question)
        {
            ArgumentNullException.ThrowIfNull(question);

            try
            {
                return question();
            }
            catch (Exception exception) when (Translate(exception) is { } error)
            {
                throw error;
            }
        }

        /// <summary>Writes JSON.</summary>
        /// <typeparam name="T">The type of the document.</typeparam>
        /// <param name="document">The document.</param>
        /// <param name="options">The options of the contract that holds its type.</param>
        /// <returns>The JSON, on one line.</returns>
        private static string Render<T>(T document, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(document, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));

        /// <summary>Makes the error for a failure that the model or the user can act on.</summary>
        /// <param name="exception">The failure.</param>
        /// <returns>The error, or <c>null</c> for a fault of the program, whose message the client does not get.</returns>
        private static McpException? Translate(Exception exception) => exception switch
        {
            McpException => null,
            ArgumentException { ParamName: { } parameter } => new McpException(
                exception.Message.Replace($" (Parameter '{parameter}')", string.Empty, StringComparison.Ordinal), exception),
            ArgumentException
                or FormatException
                or SourceRefusedException
                or EditionOperationException
                or KnowledgeUnreadableException
                or IOException
                or UnauthorizedAccessException => new McpException(exception.Message, exception),
            _ => null,
        };
    }
}
