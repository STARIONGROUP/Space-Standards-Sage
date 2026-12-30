// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Tools.Hosting
{
    using System;
    using System.CommandLine;

    using Microsoft.Extensions.DependencyInjection;

    /// <summary>
    /// How a command line is run, with a say in its services: a test gives them a website that is not there.
    /// </summary>
    internal sealed class SageInvocation : InvocationConfiguration
    {
        /// <summary>Gets what changes the services after they are registered; <c>null</c> to leave them as they are.</summary>
        public Action<IServiceCollection>? Services { get; init; }
    }
}
