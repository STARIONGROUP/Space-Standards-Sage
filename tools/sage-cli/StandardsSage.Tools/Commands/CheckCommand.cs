// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Commands
{
    using System;

    using Spectre.Console;

    using StandardsSage.Knowledge.Editions;

    /// <summary>
    /// <c>standards-sage check</c>: whether a newer edition is offered than those installed.
    /// </summary>
    public sealed class CheckCommand : OffersCommand
    {
        /// <summary>Initializes a new instance of the <see cref="CheckCommand"/> class.</summary>
        public CheckCommand()
            : base("check", "Say whether a newer edition is offered than those installed. This asks the website of ECSS")
        {
        }

        /// <summary>Writes whether a body offers a newer edition, and how to install it.</summary>
        /// <param name="body">The body.</param>
        protected override void Write(BodyEditions body)
        {
            ArgumentNullException.ThrowIfNull(body);

            var name = Markup.Escape(body.Body.ToUpperInvariant());
            var installed = body.Installed.Count == 0 ? null : Markup.Escape(body.Installed[0]);

            if (body.Newer is { } newer)
            {
                AnsiConsole.MarkupLine(installed is null
                    ? $"No edition of {name} is installed. The newest one offered is [bold]{Markup.Escape(newer)}[/]."
                    : $"{name} offers [bold]{Markup.Escape(newer)}[/], which is newer than {installed}.");
                AnsiConsole.MarkupLine(
                    $"[grey]Run 'standards-sage install --edition {Markup.Escape(newer)} --accept-licence' to download and install it.[/]");
            }
            else
            {
                AnsiConsole.MarkupLine(installed is null
                    ? $"No edition of {name} is installed, and none is offered."
                    : $"No newer edition of {name} was found than {installed}, which is installed.");
            }
        }
    }
}
