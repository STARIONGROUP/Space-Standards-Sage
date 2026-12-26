// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Hosting
{
    using System;
    using System.IO;

    using Serilog.Core;
    using Serilog.Events;
    using Serilog.Formatting.Display;

    using Spectre.Console;

    /// <summary>
    /// Writes log lines through the console that shows the progress, which puts each line above the bars.
    /// </summary>
    internal sealed class AnsiConsoleSink : ILogEventSink
    {
        /// <summary>Makes the text of a line.</summary>
        private readonly MessageTemplateTextFormatter formatter;

        /// <summary>Initializes a new instance of the <see cref="AnsiConsoleSink"/> class.</summary>
        /// <param name="outputTemplate">The form of a line.</param>
        public AnsiConsoleSink(string outputTemplate) => this.formatter = new MessageTemplateTextFormatter(outputTemplate);

        /// <summary>Writes a log line.</summary>
        /// <param name="logEvent">What is logged.</param>
        public void Emit(LogEvent logEvent)
        {
            using var line = new StringWriter();
            this.formatter.Format(logEvent, line);

            AnsiConsole.Console.Write(new Text(line.ToString()));
        }
    }
}
