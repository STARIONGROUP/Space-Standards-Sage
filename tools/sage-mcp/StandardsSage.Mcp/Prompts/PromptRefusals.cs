// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Prompts
{
    using System;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    /// <summary>
    /// Tells a client which argument of a prompt is missing. The SDK would only say that an error occurred.
    /// </summary>
    internal static class PromptRefusals
    {
        /// <summary>Wraps the handler that gives a prompt.</summary>
        /// <param name="next">The handler.</param>
        /// <returns>The handler to use.</returns>
        public static McpRequestHandler<GetPromptRequestParams, GetPromptResult> AsErrors(
            McpRequestHandler<GetPromptRequestParams, GetPromptResult> next)
        {
            ArgumentNullException.ThrowIfNull(next);

            return async (context, cancellationToken) =>
            {
                try
                {
                    return await next(context, cancellationToken);
                }
                catch (ArgumentException exception)
                {
                    throw new McpException(exception.Message, exception);
                }
            };
        }
    }
}
