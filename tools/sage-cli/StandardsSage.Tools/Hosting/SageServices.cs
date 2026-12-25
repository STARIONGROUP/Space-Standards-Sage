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

            return new ServiceCollection()
                .AddSageKnowledge(options => options.RepositoryRoot = parseResult.GetValue(GlobalOptions.RepositoryRoot))
                .AddLogging(builder =>
                {
                    builder.ClearProviders();
                    builder.AddProvider(new SerilogLoggerProvider(Logger(parseResult), dispose: true));
                    builder.SetMinimumLevel(LogLevel.Trace);
                })
                .BuildServiceProvider();
        }

        /// <summary>Makes the log.</summary>
        /// <param name="parseResult">The command line.</param>
        /// <returns>The log.</returns>
        private static Serilog.Core.Logger Logger(ParseResult parseResult)
        {
            var configuration = new LoggerConfiguration().MinimumLevel.Is(parseResult.GetValue(GlobalOptions.LogLevel));

            // With --json, standard output holds the document and nothing else.
            if (JsonOutput.IsRequested(parseResult))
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
