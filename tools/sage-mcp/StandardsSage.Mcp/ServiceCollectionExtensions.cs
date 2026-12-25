// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp
{
    using System;
    using System.Reflection;

    using Microsoft.Extensions.DependencyInjection;

    using ModelContextProtocol.Protocol;

    using StandardsSage.Mcp.Prompts;
    using StandardsSage.Mcp.Tools;

    /// <summary>
    /// Registers the MCP server.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>The name the server gives a client.</summary>
        public const string ServerName = "standardssage";

        /// <summary>
        /// Adds the server with its tools and its prompt. The caller adds the knowledge services, which the tools
        /// use, and a transport.
        /// </summary>
        /// <param name="services">The services to add to.</param>
        /// <returns>The builder of the server, to add a transport with.</returns>
        public static IMcpServerBuilder AddSageMcp(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            return services
                .AddMcpServer(options =>
                {
                    options.ServerInfo = new Implementation
                    {
                        Name = ServerName,
                        Title = "Standards Sage: engineering standards, starting with ECSS",
                        Version = typeof(ServiceCollectionExtensions).Assembly
                            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0",
                    };
                    options.ServerInstructions = ServerInstructions.Text;
                })
                .WithTools<EditionTools>()
                .WithTools<StandardTools>()
                .WithTools<ReviewTools>()
                .WithPrompts<ReviewPrompts>()
                .WithRequestFilters(filters => filters
                    .AddCallToolFilter(ToolRefusals.AsToolErrors)
                    .AddGetPromptFilter(PromptRefusals.AsErrors));
        }
    }
}
