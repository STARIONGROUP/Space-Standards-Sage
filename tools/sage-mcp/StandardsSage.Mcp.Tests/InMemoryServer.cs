// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Mcp.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Pipelines;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;

    using ModelContextProtocol.Client;
    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    using StandardsSage.Knowledge;

    /// <summary>
    /// The server on a home folder, with a client connected to it by a stream in memory.
    /// </summary>
    internal sealed class InMemoryServer : IAsyncDisposable
    {
        private readonly ServiceProvider provider;
        private readonly CancellationTokenSource stop = new();
        private readonly Task running;

        private InMemoryServer(ServiceProvider provider, Task running, McpClient client, CancellationTokenSource stop)
        {
            this.provider = provider;
            this.running = running;
            this.Client = client;
            this.stop = stop;
        }

        public McpClient Client { get; }

        public static async Task<InMemoryServer> StartAsync(DirectoryInfo home, ILoggerProvider? log = null, Action<IServiceCollection>? configure = null)
        {
            var toServer = new Pipe();
            var toClient = new Pipe();
            var services = new ServiceCollection().AddSageKnowledge(options => options.RepositoryRoot = home);

            if (log is not null)
            {
                services.AddLogging(builder => builder.AddProvider(log));
            }

            services.AddSageMcp().WithStreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream());

            configure?.Invoke(services);

            var provider = services.BuildServiceProvider();
            var stop = new CancellationTokenSource();
            var running = provider.GetRequiredService<McpServer>().RunAsync(stop.Token);
            var client = await McpClient.CreateAsync(
                new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

            return new InMemoryServer(provider, running, client, stop);
        }

        public async Task<(bool IsError, string Text)> CallAsync(
            string tool, object arguments, IProgress<ModelContextProtocol.ProgressNotificationValue>? progress = null)
        {
            var values = JsonSerializer.SerializeToElement(arguments).EnumerateObject()
                .ToDictionary(argument => argument.Name, argument => (object?)argument.Value);
            var result = await this.Client.CallToolAsync(tool, values, progress);

            return (result.IsError ?? false, ((TextContentBlock)result.Content.Single()).Text);
        }

        public async Task<JsonElement> AskAsync(string tool, object arguments)
        {
            var (isError, text) = await this.CallAsync(tool, arguments);

            return isError ? throw new InvalidOperationException(text) : JsonDocument.Parse(text).RootElement;
        }

        public async ValueTask DisposeAsync()
        {
            await this.Client.DisposeAsync();
            await this.stop.CancelAsync();

            try
            {
                await this.running;
            }
            catch (OperationCanceledException)
            {
                // That is how it stops.
            }

            await this.provider.DisposeAsync();
            this.stop.Dispose();
        }
    }
}
