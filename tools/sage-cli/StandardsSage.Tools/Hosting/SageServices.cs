// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Hosting
{
    using System;
    using System.CommandLine;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using Serilog;
    using Serilog.Events;
    using Serilog.Extensions.Logging;

    using Spectre.Console;

    using StandardsSage.Knowledge;
    using StandardsSage.Mcp;
    using StandardsSage.Tools.Commands;

    /// <summary>
    /// Makes the services for one run of a command.
    /// </summary>
    internal static class SageServices
    {
        /// <summary>The form of a log line.</summary>
        private const string OutputTemplate = "[{Level:u3}] {Message:lj}{NewLine}{Exception}";

        /// <summary>Makes the services.</summary>
        /// <param name="parseResult">The command line, whose global options decide on them.</param>
        /// <returns>The services.</returns>
        public static ServiceProvider Build(ParseResult parseResult)
        {
            ArgumentNullException.ThrowIfNull(parseResult);

            var serves = ServeCommand.Runs(parseResult);
            var services = new ServiceCollection()
                .AddSageKnowledge(options =>
                {
                    options.RepositoryRoot = parseResult.GetValue(GlobalOptions.RepositoryRoot);
                    options.OperationWait = serves ? ServeCommand.OperationWait : TimeSpan.Zero;
                })
                .AddLogging(builder =>
                {
                    builder.ClearProviders();
                    builder.AddProvider(new SerilogLoggerProvider(Logger(parseResult), dispose: true));
                    builder.SetMinimumLevel(LogLevel.Trace);
                });

            if (serves)
            {
                services.AddSageMcp().WithStdioServerTransport();
            }

            (parseResult.InvocationConfiguration as SageInvocation)?.Services?.Invoke(services);

            return services.BuildServiceProvider();
        }

        /// <summary>Makes the log.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <returns>The log.</returns>
        private static Serilog.Core.Logger Logger(ParseResult parseResult)
        {
            var level = parseResult.GetValue(GlobalOptions.LogLevel);
            var configuration = new LoggerConfiguration().MinimumLevel.Is(level);

            // The SDK writes a line for each message, and the HTTP client several for each request. A client shows them all to the user.
            if (level == LogEventLevel.Information)
            {
                foreach (var source in new[] { "ModelContextProtocol", "System.Net.Http", "Polly" })
                {
                    configuration.MinimumLevel.Override(source, LogEventLevel.Warning);
                }
            }

            // Standard output holds the JSON document, or the messages of the protocol, and nothing else.
            if (JsonOutput.IsRequested(parseResult) || ServeCommand.Runs(parseResult))
            {
                configuration.WriteTo.Console(outputTemplate: OutputTemplate, standardErrorFromLevel: LogEventLevel.Verbose);
            }
            else
            {
                configuration.WriteTo.Sink(new AnsiConsoleSink(OutputTemplate));
            }

            return configuration.CreateLogger();
        }
    }
}
