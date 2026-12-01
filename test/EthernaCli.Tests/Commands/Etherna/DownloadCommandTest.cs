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
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna
{
    public sealed class DownloadCommandTest : IDisposable
    {
        // Consts.
        private const string Content = "hello swarm";
        private const string Reference = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly string outputDirPath;
        private readonly TempDirectory tempDirectory = new();

        // Constructor and dispose.
        public DownloadCommandTest()
        {
            outputDirPath = tempDirectory.GetPath("output");
            Directory.CreateDirectory(outputDirPath);
            SetupDownloadedFile("hello.txt");
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("RESOURCE", command.CommandArgsHelpString);
            Assert.Equal("Download a resource from Swarm", command.Description);
        }

        [Fact]
        public async Task RunAsync_DeletesTheFileSavedInPartWhenTheDownloadFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.GetFileAsync(
                    It.IsAny<SwarmAddress>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<RedundancyStrategy?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new FileResponse(
                    new SwarmResponseHeaders(new Dictionary<string, IEnumerable<string>>()),
                    new InterruptedStream(Encoding.UTF8.GetBytes(Content))));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<IOException>(
                () => command.RunAsync(["-o", outputDirPath, Reference]));
            Assert.Equal("The response ended prematurely", exception.Message);
            Assert.Empty(Directory.GetFiles(outputDirPath));
        }

        [Fact]
        public async Task RunAsync_DoesNotOverwriteAnExistingFile()
        {
            // Setup.
            var existingFilePath = Path.Combine(outputDirPath, "hello.txt");
            await File.WriteAllTextAsync(existingFilePath, "already here");
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync(["-o", outputDirPath, Reference]));
            Assert.Equal($"Output file \"{existingFilePath}\" already exists", exception.Message);
            Assert.Equal("already here", await File.ReadAllTextAsync(existingFilePath));
        }

        [Theory]
        [InlineData("-a")]
        [InlineData("--anon")]
        public async Task RunAsync_DoesNotSignInAnAnonymousUser(string option)
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([option, "-o", outputDirPath, Reference]);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
            Assert.Equal(Content, await File.ReadAllTextAsync(Path.Combine(outputDirPath, "hello.txt")));
        }

        [Theory]
        [InlineData(Reference + "/site/page.html", "page.html")]
        [InlineData(Reference, Reference)]
        public async Task RunAsync_NamesTheFileAfterItsAddressWhenTheResourceDeclaresNoName(
            string address,
            string expectedFileName)
        {
            // Setup.
            SetupDownloadedFile(null);
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-o", outputDirPath, address]);

            // Assert.
            Assert.Equal(Content, await File.ReadAllTextAsync(Path.Combine(outputDirPath, expectedFileName)));
        }

        [Fact]
        public async Task RunAsync_SavesTheResourceInTheOutputDirectoryWithItsName()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-o", outputDirPath, Reference + "/site/page.html"]);

            // Assert.
            var expectedFilePath = Path.Combine(outputDirPath, "hello.txt");
            Assert.Equal(Content, await File.ReadAllTextAsync(expectedFilePath));
            gatewayServiceMock.Verify(
                g => g.GetFileAsync(
                    new SwarmAddress(Reference + "/site/page.html"),
                    null,
                    null,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Saved to {expectedFilePath}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_SavesTheResourceInTheOutputFile()
        {
            // Setup.
            var outputFilePath = Path.Combine(outputDirPath, "renamed.bin");
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["--output", outputFilePath, Reference]);

            // Assert.
            Assert.Equal(Content, await File.ReadAllTextAsync(outputFilePath));
            Assert.Equal([outputFilePath], Directory.GetFiles(outputDirPath));
        }

        [Theory]
        [InlineData("../../escaped.txt")]
        [InlineData("/tmp/escaped.txt")]
        public async Task RunAsync_SavesWithoutTheDirectoriesOfTheDeclaredName(string declaredFileName)
        {
            // Setup.
            SetupDownloadedFile(declaredFileName);
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-o", outputDirPath, Reference]);

            // Assert.
            Assert.Equal([Path.Combine(outputDirPath, "escaped.txt")], Directory.GetFiles(outputDirPath));
            Assert.Empty(Directory.GetFiles(tempDirectory.DirPath));
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-o", outputDirPath, Reference]);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnAddressNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(["not-a-reference"]));
            Assert.Equal("download: 'not-a-reference' is not a valid swarmaddress for RESOURCE.", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        [Theory]
        [InlineData("--anon")]
        [InlineData(Reference, Reference)]
        public async Task RunAsync_ThrowsWithoutExactlyOneResource(params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(args));
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        // Helpers.
        private DownloadCommand BuildCommand() =>
            CommandFactory.Create<DownloadCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
            });

        /// <summary>
        /// Answer every download with the same content, under the file name the resource declares (if any)
        /// </summary>
        private void SetupDownloadedFile(string? declaredFileName)
        {
            Dictionary<string, IEnumerable<string>> headers = new() { ["Content-Type"] = ["text/plain"] };
            if (declaredFileName is not null)
                headers["Content-Disposition"] = [$"inline; filename=\"{declaredFileName}\""];

            gatewayServiceMock
                .Setup(g => g.GetFileAsync(
                    It.IsAny<SwarmAddress>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<RedundancyStrategy?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new FileResponse(
                    new SwarmResponseHeaders(headers),
                    new MemoryStream(Encoding.UTF8.GetBytes(Content))));
        }
    }
}
