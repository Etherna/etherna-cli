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

using Etherna.CliHelper;
using Etherna.CliHelper.Services;
using Etherna.Cli.Commands.Etherna;
using Etherna.Cli.Commands.Etherna.Chunk;
using Etherna.Cli.Services;
using Etherna.SwarmSdk.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands
{
    public class EthernaCommandTest
    {
        // Fields.
        private readonly Mock<IAppVersionService> appVersionServiceMock = new();
        private readonly Mock<IChunkService> chunkServiceMock = new();
        private readonly Mock<IFileService> fileServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Fact]
        public void Description_DescribesTheProgram()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("etherna", command.Name);
            Assert.True(command.IsRootCommand);
            Assert.Equal("A CLI interface to Etherna services", command.Description);
        }

        [Fact]
        public async Task RunAsync_ChecksTheNewVersionsOncePerRun()
        {
            // Setup.
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand();

            // Action.
            await Record.ExceptionAsync(() => command.RunAsync(args, TestContext.Current.CancellationToken));

            // Assert.
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [InlineData("-i", "chunk", "create", "missing-source", "chunks")]
        [InlineData("--ignore-update", "chunk", "create", "missing-source", "chunks")]
        [InlineData("chunk", "create", "-i", "missing-source", "chunks")]
        public async Task RunAsync_DoesNotCheckTheNewVersionsWhenUpdatesAreIgnored(params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(1, "--dry", "chunk", "create", "missing-source", "chunks")]
        [InlineData(0, "chunk", "create", "missing-source", "chunks")]
        public async Task RunAsync_PrintsThatTheRunIsDryOnlyInDryMode(int expectedPrints, params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            ioServiceMock.Verify(io => io.WriteLine("Dry Run", false), Times.Exactly(expectedPrints));
        }

        [Theory]
        [InlineData]
        [InlineData("-h")]
        [InlineData("--help")]
        [InlineData("-i", "--help")]
        public async Task RunAsync_PrintsTheHelpWithItsCommandsAndOptions(params string[] args)
        {
            // Setup.
            //the help is written in pieces, as data of the program, its headers and its names in their colors
            var help = new StringBuilder();
            ioServiceMock.Setup(io => io.WriteData(It.IsAny<string?>()))
                .Callback<string?>(value => help.Append(value));
            ioServiceMock.Setup(io => io.WriteData(It.IsAny<string?>(), It.IsAny<Color>()))
                .Callback<string?, Color>((value, _) => help.Append(value));
            var command = BuildCommand();

            // Action.
            await command.RunAsync(args, TestContext.Current.CancellationToken);

            // Assert.
            var helpText = help.ToString();
            Assert.Contains("Usage:  etherna [OPTIONS] COMMAND", helpText);
            Assert.Contains("  chunk    Manage swarm chunks", helpText);
            Assert.Contains("  -k, --api-key key          Api Key (optional)", helpText);
            Assert.Contains("      --api-key-file path    Read the Api Key from a file", helpText);
            Assert.Contains("      --bee                  Use bee API", helpText);
            Assert.Contains("      --dry                  Run in dry mode. Any action on swarm gateway is performed read-only", helpText);
            Assert.Contains("      --gateway-url url      Custom gateway url", helpText);
            Assert.Contains("  -i, --ignore-update        Ignore new versions of Etherna CLI", helpText);
            Assert.Contains("  -w, --write-file path      Write each result of upload, chunk create and postage create as a JSON line to a file, or to the standard output with '-'", helpText);
            Assert.Contains("  --api-key, --api-key-file are mutual exclusive.", helpText);
            Assert.Contains("Program distributed under AGPLv3 license. Copyright since 2024 by Etherna SA.", helpText);
            Assert.Contains("You can find source code at: https://github.com/Etherna/etherna-cli", helpText);
            Assert.Contains("Run 'etherna COMMAND -h' or 'etherna COMMAND --help' for more information on a command.", helpText);
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_RunsTheSubCommand()
        {
            // Setup.
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand();

            // Assert.
            await AssertSubCommandRunAsync(command, args);
        }

        [Fact]
        public async Task RunAsync_StopsOnANewRelease()
        {
            // Setup.
            appVersionServiceMock.Setup(v => v.CheckNewVersionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand();

            // Action.
            //the sub command would throw: it doesn't find its source
            await command.RunAsync(args, TestContext.Current.CancellationToken);

            // Assert.
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [InlineData("chunk", "create", "missing-source", "chunks")]
        [InlineData("-i", "chunk", "create", "missing-source", "chunks")]
        public async Task RunAsync_WritesTheRunningVersion(params string[] args)
        {
            // Setup.
            appVersionServiceMock.Setup(v => v.CurrentVersion).Returns(new Version(1, 2, 3, 4));
            var command = BuildCommand();

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            ioServiceMock.Verify(io => io.WriteLine("Etherna CLI (v1.2.3.4)", false), Times.Once);
        }

        // Helpers.
        /// <summary>
        /// Assert the command reaches its sub command, which doesn't find the source it receives
        /// </summary>
        private static async Task AssertSubCommandRunAsync(EthernaCommand command, string[] args)
        {
            var exception = await Assert.ThrowsAsync<FileNotFoundException>(() => command.RunAsync(args));
            Assert.Equal("Source path does not exist", exception.Message);
        }

        /// <summary>
        /// Build the command with the path of chunk create, over the mocked services
        /// </summary>
        private EthernaCommand BuildCommand()
        {
            var services = new ServiceCollection();
            services.AddSingleton(appVersionServiceMock.Object);
            services.AddSingleton(chunkServiceMock.Object);
            services.AddSingleton(fileServiceMock.Object);
            services.AddSingleton(Mock.Of<IResultReporterService>());
            services.AddCliHelper(ioServiceMock.Object)
                .AddCommand<EthernaCommand>(etherna => etherna
                    .AddCommand<ChunkCommand>(chunk => chunk
                        .AddCommand<CreateCommand>()));

            return services.BuildServiceProvider().GetRequiredService<EthernaCommand>();
        }
    }
}
