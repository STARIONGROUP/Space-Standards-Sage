// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tools
{
    using System;
    using System.Text.Json;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    /// <summary>
    /// Turns the refusal of a tool into the error the client reads. The SDK would do so too, but it logs each one
    /// as an unhandled exception, also when the tool did what it should.
    /// </summary>
    internal static class ToolRefusals
    {
        /// <summary>The category of the log.</summary>
        public const string Category = "StandardsSage.Mcp.Tools";

        /// <summary>The compiled message of a refusal (event 1, information).</summary>
        private static readonly Action<ILogger, string, string, Exception?> RefusedMessage =
            LoggerMessage.Define<string, string>(LogLevel.Information, new EventId(1, "Refused"), "{Tool} refused: {Reason}");

        /// <summary>The compiled message of a failure (event 2, warning).</summary>
        private static readonly Action<ILogger, string, string, Exception?> FailedMessage =
            LoggerMessage.Define<string, string>(LogLevel.Warning, new EventId(2, "Failed"), "{Tool} failed: {Reason}");

        /// <summary>Wraps the handler that calls a tool.</summary>
        /// <param name="next">The handler.</param>
        /// <returns>The handler to use.</returns>
        public static McpRequestHandler<CallToolRequestParams, CallToolResult> AsToolErrors(
            McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        {
            ArgumentNullException.ThrowIfNull(next);

            return async (context, cancellationToken) =>
            {
                try
                {
                    return await next(context, cancellationToken);
                }
                catch (McpException exception) when (exception is not McpProtocolException)
                {
                    Log(context, exception);

                    return Error(exception.Message);
                }
                catch (Exception exception) when (exception is JsonException or ArgumentException)
                {
                    // The arguments could not be read. The SDK would only say that the call failed.
                    return Error($"The arguments do not have the form the schema of the tool asks for: {exception.Message}");
                }
            };
        }

        /// <summary>Logs a refusal, or a failure with its cause.</summary>
        /// <param name="context">The call.</param>
        /// <param name="exception">The error.</param>
        private static void Log(RequestContext<CallToolRequestParams> context, McpException exception)
        {
            if (context.Services?.GetService<ILoggerFactory>()?.CreateLogger(Category) is not { } logger)
            {
                return;
            }

            var tool = context.Params?.Name ?? "(unnamed)";

            if (Answer.IsFailure(exception))
            {
                FailedMessage(logger, tool, exception.Message, exception);
            }
            else
            {
                RefusedMessage(logger, tool, exception.Message, null);
            }
        }

        /// <summary>Makes the error a client reads.</summary>
        /// <param name="message">What is wrong and what to do about it.</param>
        /// <returns>The error.</returns>
        private static CallToolResult Error(string message) =>
            new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
    }
}
