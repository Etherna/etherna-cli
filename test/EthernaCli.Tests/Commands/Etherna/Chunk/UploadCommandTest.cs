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

using Etherna.Authentication.Native;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Etherna.SwarmSdk.Stores;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Chunk
{
    public sealed class UploadCommandTest : IDisposable
    {
        // Consts.
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly PostageBatchId batchId = new(BatchIdString);
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly Mock<IPostageBatchService> postageBatchServiceMock = new();
        private readonly TempDirectory tempDirectory = new();
        private readonly InstantTimeProvider timeProvider = new();
        private readonly List<SwarmChunk[]> uploadedBatches = [];

        // Constructor and dispose.
        public UploadCommandTest()
        {
            gatewayServiceMock
                .Setup(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .Callback<SwarmChunk[], PostageBatchId, CancellationToken>((chunks, _, _) => uploadedBatches.Add(chunks))
                .Returns(Task.CompletedTask);
            postageBatchServiceMock
                .Setup(p => p.GetUsablePostageBatchAsync(
                    It.IsAny<int>(),
                    It.IsAny<TimeSpan>(),
                    It.IsAny<bool>(),
                    It.IsAny<PostageBatchId?>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(batchId);
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheChunksDirectory()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("CHUNK_DIR", command.CommandArgsHelpString);
            Assert.Equal("Upload chunks from a directory", command.Description);
        }

        [Fact]
        public async Task RunAsync_AsksABatchForTheDepthRequiredByTheChunks()
        {
            // Setup.
            //three chunks in the same bucket, and another one alone
            WriteChunkFiles("abcd01", "abcd02", "abcd03", "ef0001");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    PostageBuckets.CollisionsToRequiredPostageBatchDepth(3),
                    TimeSpan.FromDays(365),
                    false,
                    null,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_DoesNotAskABatchForADirectoryWithoutChunks()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<CommandLineException>(
                () => command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken));
            Assert.Equal($"No chunks found in \"{tempDirectory.DirPath}\"", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    It.IsAny<int>(),
                    It.IsAny<TimeSpan>(),
                    It.IsAny<bool>(),
                    It.IsAny<PostageBatchId?>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task RunAsync_IgnoresTheFilesThatAreNotChunks()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            await File.WriteAllTextAsync(tempDirectory.GetPath("notes.txt"), "not a chunk", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(
                tempDirectory.GetPath(BuildChunkHash("ef0001") + LocalDirectoryChunkStore.SocFileExtension),
                "not a content addressed chunk", TestContext.Current.CancellationToken);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            var uploadedChunk = Assert.Single(Assert.Single(uploadedBatches));
            Assert.Equal(BuildChunkHash("abcd01"), uploadedChunk.Hash.ToString());
        }

        [Fact]
        public async Task RunAsync_PassesTheBatchToUse()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["--postage", BatchIdString, tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    It.IsAny<int>(),
                    TimeSpan.FromDays(365),
                    false,
                    batchId,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_PassesTheOptionsOfTheNewBatch()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-A", "-l", "my-label", "-t", "30", tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    It.IsAny<int>(),
                    TimeSpan.FromDays(30),
                    true,
                    null,
                    "my-label",
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_RetriesAFailedUpload()
        {
            // Setup.
            WriteChunkFiles("abcd01", "abcd02");
            gatewayServiceMock
                .SetupSequence(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"))
                .Returns(Task.CompletedTask);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.ChunksBulkUploadAsync(
                    It.Is<SwarmChunk[]>(chunks => chunks.Length == 2),
                    batchId,
                    It.IsAny<CancellationToken>()),
                Times.Exactly(2));
            Assert.Equal([TimeSpan.FromSeconds(5)], timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine("Error uploading chunks"), Times.Once);
            ioServiceMock.Verify(
                io => io.WriteException(It.Is<HttpRequestException>(e => e.Message == "gateway unavailable")),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Uploaded 2 chunks successfully."), Times.Once);
        }

        [Fact]
        public async Task RunAsync_RetriesNoUploadOfACanceledRun()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            using var cancellation = new CancellationTokenSource();
            gatewayServiceMock
                .Setup(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .Returns(() =>
                {
                    cancellation.Cancel();
                    return Task.FromException(new TaskCanceledException());
                });
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => command.RunAsync([tempDirectory.DirPath], cancellation.Token));
            gatewayServiceMock.Verify(
                g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);
            Assert.Empty(timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_RetriesNoUploadWhenTheSessionIsOver()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            gatewayServiceMock
                .Setup(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new EthernaSessionEndedException("The session is over, sign in again: invalid_grant"));
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<EthernaSessionEndedException>(
                () => command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken));
            gatewayServiceMock.Verify(
                g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);
            Assert.Empty(timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsWhenTheUploadKeepsFailing()
        {
            // Setup.
            WriteChunkFiles("abcd01", "abcd02");
            gatewayServiceMock
                .Setup(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken));
            Assert.Equal("Can't upload the chunks after 10 retries: 0 of 2 uploaded", exception.Message);
            gatewayServiceMock.Verify(
                g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()),
                Times.Exactly(10));
            ioServiceMock.Verify(
                io => io.WriteSuccessLine(It.Is<string>(l => l.Contains("successfully"))),
                Times.Never);

            //no wait follows the last attempt
            Assert.Equal(Enumerable.Repeat(TimeSpan.FromSeconds(5), 9), timeProvider.Delays);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithADirectoryThatDoesNotExist()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<DirectoryNotFoundException>(
                () => command.RunAsync([tempDirectory.GetPath("missing")], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithMoreThanOneDirectory()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(
                () => command.RunAsync([tempDirectory.DirPath, tempDirectory.DirPath], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_UploadsTheChunksInBatchesPrintingTheProgress()
        {
            // Setup.
            //one chunk more than a batch of 25000
            var chunkHashPrefixes = Enumerable.Range(0, 25001).Select(i => $"{i:x4}").ToArray();
            WriteChunkFiles(chunkHashPrefixes);
            gatewayServiceMock
                .Setup(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .Callback<SwarmChunk[], PostageBatchId, CancellationToken>((chunks, _, _) =>
                {
                    uploadedBatches.Add(chunks);
                    timeProvider.Advance(TimeSpan.FromSeconds(1.1)); //the progress is printed at most once a second
                })
                .Returns(Task.CompletedTask);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal([25000, 1], uploadedBatches.Select(b => b.Length));
            Assert.Equal(
                chunkHashPrefixes.Select(BuildChunkHash).Order(),
                uploadedBatches.SelectMany(b => b).Select(c => c.Hash.ToString()).Order());
            ioServiceMock.Verify(
                io => io.WriteProgress(It.Is<string>(l =>
                    l.StartsWith("Uploading chunks (", StringComparison.Ordinal) &&
                    l.EndsWith("%) 25000 chunks of 25001. ETA: 00:00:00", StringComparison.Ordinal)), false),
                Times.Once);
            //the last state of the progress, before the outcome
            ioServiceMock.Verify(
                io => io.WriteProgress("Uploading chunks (100.00%) 25001 chunks of 25001. ETA: 00:00:00", false),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Uploaded 25001 chunks successfully."), Times.Once);
        }

        [Fact]
        public async Task RunAsync_UploadsTheChunksOfTheDirectory()
        {
            // Setup.
            WriteChunkFiles("abcd01", "abcd02", "ef0001");
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            var uploadedChunks = Assert.Single(uploadedBatches);
            Assert.Equal(
                new[] { "abcd01", "abcd02", "ef0001" }.Select(BuildChunkHash),
                uploadedChunks.Select(c => c.Hash.ToString()).Order());
            Assert.All(uploadedChunks, c => Assert.Equal(
                File.ReadAllBytes(tempDirectory.GetPath(c.Hash + LocalDirectoryChunkStore.CacFileExtension)),
                ((SwarmCac)c).SpanData.ToArray()));
            gatewayServiceMock.Verify(
                g => g.ChunksBulkUploadAsync(It.IsAny<SwarmChunk[]>(), batchId, It.IsAny<CancellationToken>()),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Start uploading 3 chunks..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Uploaded 3 chunks successfully."), Times.Once);
        }

        [Fact]
        public async Task RunAsync_WritesTheRetriesOnTheIoService()
        {
            // Setup.
            WriteChunkFiles("abcd01");
            gatewayServiceMock
                .SetupSequence(g => g.ChunksBulkUploadAsync(
                    It.IsAny<SwarmChunk[]>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"))
                .Returns(Task.CompletedTask);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([tempDirectory.DirPath], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Retry..."), Times.Once);
        }

        // Helpers.
        private static string BuildChunkHash(string hashPrefix) => hashPrefix.PadRight(64, '0');

        private UploadCommand BuildCommand() =>
            CommandFactory.Create<UploadCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
                services.AddSingleton(postageBatchServiceMock.Object);
                services.AddSingleton<TimeProvider>(timeProvider);
            });

        /// <summary>
        /// Write a chunk file for each hash prefix: the first four digits of a hash are its bucket
        /// </summary>
        private void WriteChunkFiles(params string[] hashPrefixes)
        {
            foreach (var hashPrefix in hashPrefixes)
            {
                byte[] spanData = [.. BitConverter.GetBytes(4UL), .. hashPrefix.Take(4).Select(c => (byte)c)];
                File.WriteAllBytes(
                    tempDirectory.GetPath(BuildChunkHash(hashPrefix) + LocalDirectoryChunkStore.CacFileExtension),
                    spanData);
            }
        }
    }
}
