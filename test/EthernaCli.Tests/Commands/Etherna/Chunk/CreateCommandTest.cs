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
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Services;
using Etherna.SwarmSdk.Services;
using Etherna.SwarmSdk.Stores;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Chunk
{
    public sealed class CreateCommandTest : IDisposable
    {
        // Consts.
        private const string CreatedChunksPrefix = "Created ";
        private const string RootReferencePrefix = "Root reference: ";

        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly List<CommandResult> reportedResults = [];
        private readonly Mock<IResultReporterService> resultReporterServiceMock = new();
        private readonly TempDirectory tempDirectory = new();
        private readonly List<string?> writtenLines = [];

        // Constructor and dispose.
        public CreateCommandTest()
        {
            ioServiceMock.Setup(io => io.WriteLine(It.IsAny<string?>())).Callback<string?>(writtenLines.Add);
            resultReporterServiceMock
                .Setup(r => r.ReportResultAsync(It.IsAny<CommandResult>()))
                .Callback<CommandResult>(reportedResults.Add);
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheSourceAndTheOutputDirectory()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("SOURCE OUTPUT_DIR", command.CommandArgsHelpString);
            Assert.Equal("Create swarm chunks from a file or directory, and save locally", command.Description);
        }

        [Fact]
        public async Task RunAsync_CreatesTheChunksOfADirectory()
        {
            // Setup.
            var sourcePath = await WriteSourceDirectoryAsync();
            var outputDirPath = tempDirectory.GetPath("chunks");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([sourcePath, outputDirPath], TestContext.Current.CancellationToken);

            // Assert.
            AssertCreatedChunks(outputDirPath);
        }

        [Fact]
        public async Task RunAsync_CreatesTheChunksOfAFile()
        {
            // Setup.
            var sourcePath = await WriteSourceFileAsync("source.bin", 10000);
            var outputDirPath = tempDirectory.GetPath("chunks");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([sourcePath, outputDirPath], TestContext.Current.CancellationToken);

            // Assert.
            AssertCreatedChunks(outputDirPath);
        }

        [Fact]
        public async Task RunAsync_CreatesTheOutputDirectory()
        {
            // Setup.
            var sourcePath = await WriteSourceFileAsync("source.bin", 100);
            var outputDirPath = tempDirectory.GetPath("not", "existing", "chunks");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([sourcePath, outputDirPath], TestContext.Current.CancellationToken);

            // Assert.
            Assert.True(Directory.Exists(outputDirPath));
        }

        [Fact]
        public async Task RunAsync_GivesTheSameReferenceToTheSameSource()
        {
            // Setup.
            var sourcePath = await WriteSourceDirectoryAsync();

            // Action.
            await BuildCommand().RunAsync([sourcePath, tempDirectory.GetPath("first-chunks")], TestContext.Current.CancellationToken);
            await BuildCommand().RunAsync([sourcePath, tempDirectory.GetPath("second-chunks")], TestContext.Current.CancellationToken);

            // Assert.
            var references = writtenLines.Where(l => l!.StartsWith(RootReferencePrefix, StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, references.Length);
            Assert.Equal(references[0], references[1]);
        }

        [Fact]
        public async Task RunAsync_ReportsTheChunksCreated()
        {
            // Setup.
            var sourcePath = await WriteSourceFileAsync("source.bin", 10000);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([sourcePath, tempDirectory.GetPath("chunks")], TestContext.Current.CancellationToken);

            // Assert.
            resultReporterServiceMock.Verify(r => r.StartReportAsync(), Times.Once);
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Created, reportedResult.Outcome);
            Assert.Null(reportedResult.Exception);
            Assert.Null(reportedResult.PostageBatchId);
            Assert.Contains($"{RootReferencePrefix}{reportedResult.Reference}", writtenLines);
            Assert.Equal(sourcePath, reportedResult.Source);
        }

        [Fact]
        public async Task RunAsync_SetsTheIndexFileOfADirectory()
        {
            // Setup.
            var sourcePath = await WriteSourceDirectoryAsync();

            // Action.
            await BuildCommand().RunAsync([sourcePath, tempDirectory.GetPath("plain-chunks")], TestContext.Current.CancellationToken);
            await BuildCommand().RunAsync(
                ["--index-filename", "home.html", sourcePath, tempDirectory.GetPath("indexed-chunks")], TestContext.Current.CancellationToken);

            // Assert.
            var references = writtenLines.Where(l => l!.StartsWith(RootReferencePrefix, StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, references.Length);
            Assert.NotEqual(references[0], references[1]);
        }

        [Fact]
        public async Task RunAsync_ThrowsWhenAChunkCanNotBeWritten()
        {
            // Setup.
            var sourcePath = await WriteSourceFileAsync("source.bin", 10000);
            var writtenDirPath = tempDirectory.GetPath("written-chunks");
            await BuildCommand().RunAsync([sourcePath, writtenDirPath], TestContext.Current.CancellationToken);
            reportedResults.Clear();

            //a directory has the name of the file of a chunk
            var outputDirPath = tempDirectory.GetPath("chunks");
            Directory.CreateDirectory(Path.Combine(
                outputDirPath,
                Path.GetFileName(Directory.GetFiles(writtenDirPath)[0])));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAnyAsync<Exception>(
                () => command.RunAsync([sourcePath, outputDirPath], TestContext.Current.CancellationToken));

            //the source is reported as failed
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithASourceThatDoesNotExist()
        {
            // Setup.
            var sourcePath = tempDirectory.GetPath("missing");
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<FileNotFoundException>(
                () => command.RunAsync([sourcePath, tempDirectory.GetPath("chunks")], TestContext.Current.CancellationToken));

            //the source is reported as failed
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);
            Assert.Null(reportedResult.Reference);
            Assert.Equal(sourcePath, reportedResult.Source);
        }

        [Theory]
        [InlineData("source")]
        [InlineData("source", "chunks", "more")]
        public async Task RunAsync_ThrowsWithoutExactlyTheSourceAndTheOutputDirectory(params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(args, TestContext.Current.CancellationToken));
        }

        // Helpers.
        private void AssertCreatedChunks(string outputDirPath)
        {
            var chunkFiles = Directory.GetFiles(outputDirPath, '*' + LocalDirectoryChunkStore.CacFileExtension);
            Assert.NotEmpty(chunkFiles);
            Assert.Contains($"{CreatedChunksPrefix}{chunkFiles.Length} chunks", writtenLines);

            var rootReference = Assert.Single(
                writtenLines,
                l => l!.StartsWith(RootReferencePrefix, StringComparison.Ordinal))![RootReferencePrefix.Length..];
            Assert.Contains(
                Path.Combine(outputDirPath, rootReference + LocalDirectoryChunkStore.CacFileExtension),
                chunkFiles);
        }

        private CreateCommand BuildCommand() =>
            CommandFactory.Create<CreateCommand>(ioServiceMock.Object, services =>
            {
                services.AddTransient<IChunkService, ChunkService>();
                services.AddTransient<IFileService, FileService>();
                services.AddSingleton(resultReporterServiceMock.Object);
            });

        private async Task<string> WriteSourceDirectoryAsync()
        {
            Directory.CreateDirectory(tempDirectory.GetPath("source", "assets"));
            await File.WriteAllTextAsync(tempDirectory.GetPath("source", "home.html"), "<html><body>home</body></html>");
            await File.WriteAllTextAsync(tempDirectory.GetPath("source", "index.html"), "<html><body>hello</body></html>");
            await WriteSourceFileAsync(Path.Combine("source", "assets", "data.bin"), 10000);
            return tempDirectory.GetPath("source");
        }

        private async Task<string> WriteSourceFileAsync(string relativePath, int size)
        {
            var filePath = tempDirectory.GetPath(relativePath);
            await File.WriteAllBytesAsync(filePath, Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray());
            return filePath;
        }
    }
}
