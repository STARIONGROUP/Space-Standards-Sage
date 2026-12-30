// SPDX-FileCopyrightText: 2026 Starion Group S.A.
// SPDX-License-Identifier: Apache-2.0

namespace StandardsSage.Knowledge.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.DependencyInjection;

    using StandardsSage.Knowledge.Sources.Ecss;

    /// <summary>
    /// A website of ECSS that is not there: it gives the files that were published on it, and 404 for the rest.
    /// </summary>
    internal sealed class FakeSite : HttpMessageHandler, IHttpClientFactory
    {
        /// <summary>The folder of the files.</summary>
        public const string Folder = "https://ecss.nl/wp-content/uploads/2031/01/";

        private readonly Dictionary<string, Func<HttpContent>> files = [];

        private readonly Dictionary<string, Uri> redirects = [];

        /// <summary>Gets the addresses that were asked for.</summary>
        public List<string> Requests { get; } = [];

        /// <summary>Gives the address of a file.</summary>
        public static Uri AddressOf(string fileName) => new(Folder + fileName);

        /// <summary>Lets the page list exports, by the names of their files.</summary>
        public FakeSite List(params string[] fileNames) =>
            this.Page(string.Join('\n', Array.ConvertAll(fileNames, name => $"<p><a href=\"{Folder}{name}\" target=\"_blank\">{name}</a></p>")));

        /// <summary>Gives the page.</summary>
        public FakeSite Page(string html) => this.Publish(EcssSite.Page, () => new StringContent(html));

        /// <summary>Puts a file on the site.</summary>
        public FakeSite Publish(string fileName, FileInfo file) =>
            this.Publish(AddressOf(fileName), () => new ByteArrayContent(File.ReadAllBytes(file.FullName)));

        /// <summary>Puts something on the site.</summary>
        public FakeSite Publish(Uri address, Func<HttpContent> content)
        {
            this.files[address.AbsoluteUri] = content;

            return this;
        }

        /// <summary>Lets an address give something that comes from another one, as the real client does after a redirect.</summary>
        public FakeSite Redirect(Uri address, Uri origin)
        {
            this.redirects[address.AbsoluteUri] = origin;

            return this.Publish(address, () => new StringContent("something"));
        }

        /// <summary>Makes the services ask this site.</summary>
        public void Register(IServiceCollection services) =>
            services.AddHttpClient(EcssSite.ClientName).ConfigurePrimaryHttpMessageHandler(() => this);

        /// <summary>Makes a client that asks this site, without the retries of the real one.</summary>
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            this.Requests.Add(address);

            if (this.redirects.TryGetValue(address, out var origin))
            {
                request.RequestUri = origin;
            }

            return Task.FromResult(this.files.TryGetValue(address, out var content)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = content(), RequestMessage = request }
                : new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
        }
    }
}
