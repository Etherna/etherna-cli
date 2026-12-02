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
using System.IO;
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
            var command = BuildCommand([]);

            // Assert.
            Assert.Equal("etherna", command.Name);
            Assert.True(command.IsRootCommand);
            Assert.StartsWith("A CLI interface to Etherna services.", command.Description, StringComparison.Ordinal);
            Assert.Contains("https://github.com/Etherna/etherna-cli", command.Description);
        }

        [Fact]
        public async Task RunAsync_ChecksTheNewVersionsOncePerRun()
        {
            // Setup.
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand(args);

            // Action.
            await Record.ExceptionAsync(() => command.RunAsync(args));

            // Assert.
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(), Times.Once);
        }

        [Theory]
        [InlineData("-i", "chunk", "create", "missing-source", "chunks")]
        [InlineData("--ignore-update", "chunk", "create", "missing-source", "chunks")]
        [InlineData("chunk", "create", "-i", "missing-source", "chunks")]
        public async Task RunAsync_DoesNotCheckTheNewVersionsWhenUpdatesAreIgnored(params string[] args)
        {
            // Setup.
            var command = BuildCommand(args);

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(), Times.Never);
        }

        [Theory]
        [InlineData(1, "--dry", "chunk", "create", "missing-source", "chunks")]
        [InlineData(0, "chunk", "create", "missing-source", "chunks")]
        public async Task RunAsync_PrintsThatTheRunIsDryOnlyInDryMode(int expectedPrints, params string[] args)
        {
            // Setup.
            var command = BuildCommand(args);

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            ioServiceMock.Verify(io => io.WriteLine("Dry Run"), Times.Exactly(expectedPrints));
        }

        [Theory]
        [InlineData]
        [InlineData("-h")]
        [InlineData("--help")]
        [InlineData("-i", "--help")]
        public async Task RunAsync_PrintsTheHelpWithItsCommandsAndOptions(params string[] args)
        {
            // Setup.
            var command = BuildCommand(args);

            // Action.
            await command.RunAsync(args);

            // Assert.
            ioServiceMock.Verify(
                io => io.Write(It.Is<string?>(help =>
                    help != null &&
                    help.Contains("Usage:  etherna [OPTIONS] COMMAND") &&
                    help.Contains("  chunk    Manage swarm chunks") &&
                    help.Contains("  -k, --api-key string         Api Key (optional)") &&
                    help.Contains("      --api-key-file string    Read the Api Key from a file") &&
                    help.Contains("      --bee                    Use bee API") &&
                    help.Contains("      --dry                    Run in dry mode. Any action on swarm gateway is performed read-only") &&
                    help.Contains("      --gateway-url string     Custom gateway url") &&
                    help.Contains("  -i, --ignore-update          Ignore new versions of Etherna CLI") &&
                    help.Contains("  --api-key, --api-key-file are mutual exclusive.") &&
                    help.Contains("Run 'etherna COMMAND -h' or 'etherna COMMAND --help' for more information on a command."))),
                Times.Once);
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(), Times.Never);
        }

        [Fact]
        public async Task RunAsync_RunsTheSubCommand()
        {
            // Setup.
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand(args);

            // Assert.
            await AssertSubCommandRunAsync(command, args);
        }

        [Fact]
        public async Task RunAsync_StopsOnANewRelease()
        {
            // Setup.
            appVersionServiceMock.Setup(v => v.CheckNewVersionAsync()).ReturnsAsync(true);
            string[] args = ["chunk", "create", "missing-source", "chunks"];
            var command = BuildCommand(args);

            // Action.
            //the sub command would throw: it doesn't find its source
            await command.RunAsync(args);

            // Assert.
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(), Times.Once);
        }

        [Theory]
        [InlineData("chunk", "create", "--bee", "source", "chunks")]
        [InlineData("chunk", "create", "--dry", "source", "chunks")]
        [InlineData("chunk", "--gateway-url", "http://localhost:1633/", "create", "source", "chunks")]
        [InlineData("chunk", "create", "-k", "id.secret", "source", "chunks")]
        [InlineData("chunk", "create", "--api-key-file", "key.txt", "source", "chunks")]
        [InlineData("-i", "chunk", "create", "-k", "id.secret", "source", "chunks")]
        [InlineData("--bee", "chunk", "create", "--api-key", "id.secret", "source", "chunks")]
        public async Task RunAsync_ThrowsWithAnOptionOfTheServicesAfterTheFirstCommand(params string[] args)
        {
            // Setup.
            var command = BuildCommand(args);

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(args));
            Assert.Equal(
                "--api-key, --api-key-file, --bee, --dry and --gateway-url are accepted only before the first command",
                exception.Message);
            appVersionServiceMock.Verify(v => v.CheckNewVersionAsync(), Times.Never);
            chunkServiceMock.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("chunk", "create", "missing-source", "chunks")]
        [InlineData("-i", "chunk", "create", "missing-source", "chunks")]
        public async Task RunAsync_WritesTheRunningVersion(params string[] args)
        {
            // Setup.
            appVersionServiceMock.Setup(v => v.CurrentVersion).Returns(new Version(1, 2, 3, 4));
            var command = BuildCommand(args);

            // Assert.
            await AssertSubCommandRunAsync(command, args);
            ioServiceMock.Verify(io => io.WriteLine("Etherna CLI (v1.2.3.4)"), Times.Once);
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
        /// Build the command as the program does: with the root options read at the start of the args
        /// </summary>
        private EthernaCommand BuildCommand(string[] args)
        {
            var startupOptions = new EthernaCommandOptions();
            try
            {
                startupOptions.ParseArgs(args, ioServiceMock.Object);
            }
            catch (ArgumentException)
            {
                //something else than a root option at the start of the args, like a help request
            }

            var services = new ServiceCollection();
            services.AddSingleton(startupOptions);
            services.AddSingleton(appVersionServiceMock.Object);
            services.AddSingleton(chunkServiceMock.Object);
            services.AddSingleton(fileServiceMock.Object);
            services.AddCliHelper<ConsoleIoService>()
                .AddCommand<EthernaCommand>(etherna => etherna
                    .AddCommand<ChunkCommand>(chunk => chunk
                        .AddCommand<CreateCommand>()));
            services.AddSingleton(ioServiceMock.Object); //replaces the console io service

            return services.BuildServiceProvider().GetRequiredService<EthernaCommand>();
        }
    }
}
