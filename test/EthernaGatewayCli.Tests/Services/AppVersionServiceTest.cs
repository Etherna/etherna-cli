// Copyright 2024-present Etherna SA
// This file is part of Etherna Gateway CLI.
// 
// Etherna Gateway CLI is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation,
// either version 3 of the License, or (at your option) any later version.
// 
// Etherna Gateway CLI is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License along with Etherna Gateway CLI.
// If not, see <https://www.gnu.org/licenses/>.

using Etherna.CliHelper.Services;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Services
{
    public class AppVersionServiceTest
    {
        // Fields.
        private readonly Mock<IHttpClientFactory> httpClientFactoryMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly List<HttpRequestMessage> requests = [];

        // Tests.
        [Fact]
        public async Task CheckNewVersionAsync_AsksGitHubTheReleasesOfTheRepository()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse("v0.0.1"));

            // Action.
            await appVersionService.CheckNewVersionAsync();

            // Assert.
            var request = Assert.Single(requests);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(
                "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases",
                request.RequestUri!.ToString());
            Assert.NotEmpty(request.Headers.UserAgent); //GitHub refuses the requests without it
        }

        [Fact]
        public async Task CheckNewVersionAsync_ReportsAFailedRequest()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(
                _ => throw new HttpRequestException("github unreachable"));

            // Action.
            var result = await appVersionService.CheckNewVersionAsync();

            // Assert.
            Assert.False(result);
            ioServiceMock.Verify(
                io => io.WriteErrorLine(It.Is<string>(e =>
                    e.Contains("Unable to check last version on GitHub") &&
                    e.Contains("Error: github unreachable"))),
                Times.Once);
        }

        [Fact]
        public async Task CheckNewVersionAsync_ReportsTheLastReleaseWhenItIsNewer()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(
                _ => BuildReleasesResponse("v0.0.1", "v999.1.0", "v999.0.2"));

            // Action.
            var result = await appVersionService.CheckNewVersionAsync();

            // Assert.
            Assert.True(result);
            ioServiceMock.Verify(
                io => io.WriteLine(It.Is<string?>(l =>
                    l != null &&
                    l.Contains("A new release is available: 999.1.0") &&
                    l.Contains(BuildReleaseUrl("v999.1.0")))),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task CheckNewVersionAsync_ReturnsFalseWithNoReleases()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse());

            // Action.
            var result = await appVersionService.CheckNewVersionAsync();

            // Assert.
            Assert.False(result);
            VerifyNoNewReleaseReported();
        }

        [Fact]
        public async Task CheckNewVersionAsync_ReturnsFalseWithoutANewerRelease()
        {
            // Setup.
            var currentTag = "v" + GetAssemblyFileVersion();
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse("v0.0.1", currentTag));

            // Action.
            var result = await appVersionService.CheckNewVersionAsync();

            // Assert.
            Assert.False(result);
            VerifyNoNewReleaseReported();
        }

        [Fact]
        public async Task CheckNewVersionAsync_WritesTheRunningVersion()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse());

            // Action.
            await appVersionService.CheckNewVersionAsync();

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine($"Etherna Gateway CLI (v{GetAssemblyFileVersion()})"), Times.Once);
        }

        [Fact]
        public void CurrentVersion_IsTheFileVersionOfTheAssembly()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse());

            // Action.
            var result = appVersionService.CurrentVersion;

            // Assert.
            Assert.Equal(GetAssemblyFileVersion(), result);
        }

        [Fact]
        public void CurrentVersion_ReturnsTheSameInstanceAtEveryRead()
        {
            // Setup.
            var appVersionService = BuildAppVersionService(_ => BuildReleasesResponse());

            // Action.
            var firstResult = appVersionService.CurrentVersion;
            var secondResult = appVersionService.CurrentVersion;

            // Assert.
            Assert.Same(firstResult, secondResult);
        }

        // Helpers.
        /// <summary>
        /// Build the service on a client answering from memory, instead of the GitHub api
        /// </summary>
        private AppVersionService BuildAppVersionService(Func<HttpRequestMessage, HttpResponseMessage> buildResponse)
        {
            httpClientFactoryMock
                .Setup(f => f.CreateClient(It.IsAny<string>()))
                .Returns(() => new HttpClient(new StubHttpMessageHandler(request =>
                {
                    requests.Add(request);
                    return buildResponse(request);
                })));

            return new AppVersionService(httpClientFactoryMock.Object, ioServiceMock.Object);
        }

        /// <summary>
        /// The releases as the GitHub api lists them, with the only fields the service reads
        /// </summary>
        private static HttpResponseMessage BuildReleasesResponse(params string[] tags) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "[" + string.Join(",", tags.Select(tag =>
                        $$"""{"tag_name":"{{tag}}","html_url":"{{BuildReleaseUrl(tag)}}"}""")) + "]",
                    Encoding.UTF8,
                    "application/json")
            };

        private static string BuildReleaseUrl(string tag) =>
            $"https://github.com/Etherna/etherna-gateway-cli/releases/tag/{tag}";

        private static Version GetAssemblyFileVersion() =>
            new(typeof(AppVersionService).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version);

        private void VerifyNoNewReleaseReported()
        {
            ioServiceMock.Verify(
                io => io.WriteLine(It.Is<string?>(l => l != null && l.Contains("A new release is available"))),
                Times.Never);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }
    }
}
