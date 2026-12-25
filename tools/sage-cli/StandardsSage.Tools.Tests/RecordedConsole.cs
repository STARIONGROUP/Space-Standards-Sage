// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Tests
{
    using System;

    using Spectre.Console;
    using Spectre.Console.Testing;

    /// <summary>
    /// Records what the commands write, until it is disposed. It is too wide for a sentence to be broken.
    /// </summary>
    internal sealed class RecordedConsole : IDisposable
    {
        private readonly IAnsiConsole previous = AnsiConsole.Console;
        private readonly TestConsole console = new();

        public RecordedConsole()
        {
            this.console.Profile.Width = 1000;
            AnsiConsole.Console = this.console;
        }

        public string Output => this.console.Output;

        public void Dispose()
        {
            AnsiConsole.Console = this.previous;
            this.console.Dispose();
        }
    }
}
