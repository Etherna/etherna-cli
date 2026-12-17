// Copyright 2024-present Etherna SA
// This file is part of Etherna CLI.
// 
// Etherna CLI is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation,
// either version 3 of the License, or (at your option) any later version.
// 
// Etherna CLI is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License along with Etherna CLI.
// If not, see <https://www.gnu.org/licenses/>.

using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Services;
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

namespace Etherna.Cli.Commands.Etherna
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
        public async Task RunAsync_DeletesTheFileOfACanceledDownload()
        {
            // Setup.
            //the run is canceled once the file is created, before its content is saved
            using var cancellation = new CancellationTokenSource();
            gatewayServiceMock
                .Setup(g => g.GetFileAsync(
                    It.IsAny<SwarmAddress>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<RedundancyStrategy?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(() =>
                {
                    cancellation.Cancel();
                    return new FileResponse(
                        new SwarmResponseHeaders(new Dictionary<string, IEnumerable<string>>()),
                        new MemoryStream(Encoding.UTF8.GetBytes(Content)));
                });
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => command.RunAsync(["-o", outputDirPath, Reference], cancellation.Token));
            Assert.Empty(Directory.GetFiles(outputDirPath));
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
                () => command.RunAsync(["-o", outputDirPath, Reference], TestContext.Current.CancellationToken));
            Assert.Equal("The response ended prematurely", exception.Message);
            Assert.Empty(Directory.GetFiles(outputDirPath));
        }

        [Fact]
        public async Task RunAsync_DoesNotOverwriteAnExistingFile()
        {
            // Setup.
            var existingFilePath = Path.Combine(outputDirPath, "hello.txt");
            await File.WriteAllTextAsync(existingFilePath, "already here", TestContext.Current.CancellationToken);
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync(["-o", outputDirPath, Reference], TestContext.Current.CancellationToken));
            Assert.Equal($"Output file \"{existingFilePath}\" already exists", exception.Message);
            Assert.Equal("already here", await File.ReadAllTextAsync(existingFilePath, TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData("-a")]
        [InlineData("--anon")]
        public async Task RunAsync_DoesNotSignInAnAnonymousUser(string option)
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([option, "-o", outputDirPath, Reference], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            Assert.Equal(Content, await File.ReadAllTextAsync(Path.Combine(outputDirPath, "hello.txt"), TestContext.Current.CancellationToken));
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
            await command.RunAsync(["-o", outputDirPath, address], TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(Content, await File.ReadAllTextAsync(Path.Combine(outputDirPath, expectedFileName), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task RunAsync_SavesTheResourceInTheOutputDirectoryWithItsName()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-o", outputDirPath, Reference + "/site/page.html"], TestContext.Current.CancellationToken);

            // Assert.
            var expectedFilePath = Path.Combine(outputDirPath, "hello.txt");
            Assert.Equal(Content, await File.ReadAllTextAsync(expectedFilePath, TestContext.Current.CancellationToken));
            gatewayServiceMock.Verify(
                g => g.GetFileAsync(
                    new SwarmAddress(Reference + "/site/page.html"),
                    null,
                    null,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine($"Saved to {expectedFilePath}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_SavesTheResourceInTheOutputFile()
        {
            // Setup.
            var outputFilePath = Path.Combine(outputDirPath, "renamed.bin");
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["--output", outputFilePath, Reference], TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(Content, await File.ReadAllTextAsync(outputFilePath, TestContext.Current.CancellationToken));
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
            await command.RunAsync(["-o", outputDirPath, Reference], TestContext.Current.CancellationToken);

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
            await command.RunAsync(["-o", outputDirPath, Reference], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnAddressNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(["not-a-reference"], TestContext.Current.CancellationToken));
            Assert.Equal("download: 'not-a-reference' is not valid for RESOURCE address.", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData("--anon")]
        [InlineData(Reference, Reference)]
        public async Task RunAsync_ThrowsWithoutExactlyOneResource(params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(args, TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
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
