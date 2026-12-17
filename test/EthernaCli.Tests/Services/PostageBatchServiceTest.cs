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

using Etherna.CliHelper.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using Etherna.SwarmSdk.Exceptions;
using Etherna.SwarmSdk.Models;
using Etherna.SwarmSdk.Services;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Services
{
    public sealed class PostageBatchServiceTest : IDisposable
    {
        // Consts.
        private const int BatchDepth = 20;
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";
        private const string TxHashString = "0x9d0ffa0b3ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e51";

        // Fields.
        private readonly PostageBatchId batchId = new(BatchIdString);
        private readonly TimeSpan batchTtl = TimeSpan.FromDays(30);
        private readonly BzzValue chainPrice = BzzValue.FromPlurString("24000");
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly Queue<ConsoleKeyInfo> pressedKeys = new();
        private readonly TempDirectory tempDirectory = new();

        // Constructor and dispose.
        public PostageBatchServiceTest()
        {
            gatewayServiceMock
                .Setup(g => g.BuyPostageBatchAsync(
                    It.IsAny<BzzValue>(),
                    It.IsAny<int>(),
                    It.IsAny<string?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<ulong?>(),
                    It.IsAny<XDaiValue?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<Action<PostageBatchId>?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<CancellationToken>()))
                .Callback((BzzValue _, int _, string? _, bool? _, ulong? _, XDaiValue? _,
                    Action? onWaitingBatchCreation, Action<PostageBatchId>? onBatchCreated,
                    Action? onWaitingBatchUsable, Action? onBatchUsable, CancellationToken _) =>
                {
                    onWaitingBatchCreation?.Invoke();
                    onBatchCreated?.Invoke(batchId);
                    onWaitingBatchUsable?.Invoke();
                    onBatchUsable?.Invoke();
                })
                .ReturnsAsync((batchId, new EthTxHash(TxHashString)));
            gatewayServiceMock
                .Setup(g => g.GetChainStateAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ChainState(1000, 1000, chainPrice, BzzValue.FromPlurString("1000000"), 17280));
            //each key pressed is read once: the question is asked again until its answer is valid, and a key always
            //there, but never valid, would have it asked forever, with the mock keeping every call in memory
            ioServiceMock
                .Setup(io => io.ReadKey(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Returns(() => pressedKeys.TryDequeue(out var key) ? key : throw new EndOfStreamException("No key pressed"));
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public async Task CalculatePostageBatchDepthAsync_ReturnsTheDepthRequiredByADirectory()
        {
            // Setup.
            var directoryPath = tempDirectory.GetPath("site");
            Directory.CreateDirectory(Path.Combine(directoryPath, "assets"));
            await File.WriteAllTextAsync(Path.Combine(directoryPath, "index.html"), "<html></html>", TestContext.Current.CancellationToken);
            await WriteSourceFileAsync(Path.Combine("site", "assets", "data.bin"), 10000);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.CalculatePostageBatchDepthAsync(
                [directoryPath],
                0,
                RedundancyLevel.None, TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(PostageBatch.MinDepth, result);
        }

        [Theory]
        [InlineData(0, RedundancyLevel.None)]
        [InlineData(2, RedundancyLevel.Medium)]
        public async Task CalculatePostageBatchDepthAsync_ReturnsTheDepthRequiredByTheFiles(
            ushort compactLevel,
            RedundancyLevel redundancyLevel)
        {
            // Setup.
            var firstFilePath = await WriteSourceFileAsync("first.bin", 10000);
            var secondFilePath = await WriteSourceFileAsync("second.txt", 100);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.CalculatePostageBatchDepthAsync(
                [firstFilePath, secondFilePath],
                compactLevel,
                redundancyLevel, TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(PostageBatch.MinDepth, result);
        }

        [Fact]
        public async Task CalculatePostageBatchDepthAsync_ThrowsWithAPathThatDoesNotExist()
        {
            // Setup.
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Assert.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => postageBatchService.CalculatePostageBatchDepthAsync(
                    [tempDirectory.GetPath("missing")],
                    0,
                    RedundancyLevel.None, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task CalculatePostageBatchDepthAsync_ThrowsWithoutPaths()
        {
            // Setup.
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Assert.
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => postageBatchService.CalculatePostageBatchDepthAsync(null!, 0, RedundancyLevel.None, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => postageBatchService.CalculatePostageBatchDepthAsync([], 0, RedundancyLevel.None, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task CalculatePostageBatchDepthAsync_WritesItsProgress()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync("source.bin", 100);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            await postageBatchService.CalculatePostageBatchDepthAsync([filePath], 0, RedundancyLevel.None, TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.Write("Calculating required postage batch depth... "), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Done"), Times.Once);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_AsksAgainAfterAKeyNotValid()
        {
            // Setup.
            pressedKeys.Enqueue(new ConsoleKeyInfo('x', ConsoleKey.X, false, false, false));
            pressedKeys.Enqueue(new ConsoleKeyInfo('y', ConsoleKey.Y, false, false, false));
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, null, null, TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(batchId, result);
            ioServiceMock.Verify(io => io.WriteLine("Invalid selection"), Times.Once);
            ioServiceMock.Verify(io => io.ReadKey(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Theory]
        [InlineData('y', ConsoleKey.Y)]
        [InlineData('\r', ConsoleKey.Enter)]
        public async Task GetUsablePostageBatchAsync_BuysANewBatchAfterTheConfirmation(char keyChar, ConsoleKey key)
        {
            // Setup.
            pressedKeys.Enqueue(new ConsoleKeyInfo(keyChar, key, false, false, false));
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.GetUsablePostageBatchAsync(
                BatchDepth,
                batchTtl,
                false,
                null,
                "my-label", TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(batchId, result);
            VerifyBoughtBatch("my-label", Times.Once());
            ioServiceMock.Verify(
                io => io.ReadKey(
                    "Confirm the batch purchase? Y to confirm, N to deny [Y|n]",
                    It.IsAny<CancellationToken>()),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Created postage batch: {BatchIdString}"), Times.Once);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_BuysANewBatchWithoutConfirmationWhenAutoPurchased()
        {
            // Setup.
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, true, null, null, TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(batchId, result);
            VerifyBoughtBatch(null, Times.Once());
            ioServiceMock.Verify(io => io.ReadKey(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_DoesNotBuyABatchWhenThePurchaseIsDenied()
        {
            // Setup.
            pressedKeys.Enqueue(new ConsoleKeyInfo('n', ConsoleKey.N, false, false, false));
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Assert.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, null, null, TestContext.Current.CancellationToken));
            VerifyBoughtBatch(null, Times.Never());
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_HandsTheCancellationTokenToTheConfirmation()
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            pressedKeys.Enqueue(new ConsoleKeyInfo('y', ConsoleKey.Y, false, false, false));
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            await postageBatchService.GetUsablePostageBatchAsync(
                BatchDepth,
                batchTtl,
                false,
                null,
                null,
                cancellation.Token);

            // Assert.
            ioServiceMock.Verify(io => io.ReadKey(It.IsAny<string>(), cancellation.Token), Times.Once);
            gatewayServiceMock.Verify(g => g.GetChainStateAsync(cancellation.Token), Times.Once);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_PrintsTheCostOfTheNewBatch()
        {
            // Setup.
            var amount = PostageBatch.CalculateAmount(chainPrice, batchTtl);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            await postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, true, null, null, TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteLine(
                    $"Required postage batch Depth: {BatchDepth}, Amount: {amount.ToPlurString()}, " +
                    $"BZZ price: {PostageBatch.CalculatePrice(amount, BatchDepth)}"),
                Times.Once);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_PrintsTheProgressOfThePurchase()
        {
            // Setup.
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            await postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, true, null, null, TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.Write("Waiting for batch created... (it may take a while)"), Times.Once);
            ioServiceMock.Verify(io => io.Write("Waiting for batch being usable... (it may take a while)"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine(". Done"), Times.Exactly(2));
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_ReportsABatchToUseNotReadLive()
        {
            // Setup.
            SetupPostageBatch(isUsable: true, error: "owner node unreachable");
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, batchId, null, TestContext.Current.CancellationToken));
            Assert.Equal(
                $"Unable to read postage batch \"{BatchIdString}\": owner node unreachable",
                exception.Message);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_ReportsABatchToUseNotUsable()
        {
            // Setup.
            SetupPostageBatch(isUsable: false, error: null);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, batchId, null, TestContext.Current.CancellationToken));
            Assert.Equal($"Postage batch \"{BatchIdString}\" is not usable.", exception.Message);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task GetUsablePostageBatchAsync_ReportsABatchToUseUnknownToTheNode(SwarmClients apiCompatibility)
        {
            // Setup.
            var gatewayService = FakeNode.BuildGatewayService(
                apiCompatibility,
                HttpStatusCode.NotFound,
                """{"code":404,"message":"issuer does not exist"}""");
            var postageBatchService = BuildPostageBatchService(gatewayService);

            // Assert.
            var exception = await Assert.ThrowsAnyAsync<SwarmSdkApiException>(
                () => postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, batchId, null, TestContext.Current.CancellationToken));
            Assert.Equal(404, exception.StatusCode);
            ioServiceMock.Verify(
                io => io.WriteErrorLine($"Unable to find postage batch \"{BatchIdString}\"."),
                Times.Once);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_ReturnsTheUsableBatchToUse()
        {
            // Setup.
            SetupPostageBatch(isUsable: true, error: null);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            var result = await postageBatchService.GetUsablePostageBatchAsync(
                BatchDepth,
                batchTtl,
                false,
                batchId,
                null, TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(batchId, result);
            VerifyBoughtBatch(null, Times.Never());
            ioServiceMock.Verify(io => io.ReadKey(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task GetUsablePostageBatchAsync_WarnsOnTheIoServiceThatTheBatchToUseIsNotChecked()
        {
            // Setup.
            SetupPostageBatch(isUsable: true, error: null);
            var postageBatchService = BuildPostageBatchService(gatewayServiceMock.Object);

            // Action.
            await postageBatchService.GetUsablePostageBatchAsync(BatchDepth, batchTtl, false, batchId, null, TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteLine("Attention! Provided postage batch will be used without requirements checks!"),
                Times.Once);
        }

        // Helpers.
        private PostageBatchService BuildPostageBatchService(IGatewayService gatewayService) =>
            new(new ChunkService(), new FileService(), gatewayService, ioServiceMock.Object);

        private void SetupPostageBatch(bool isUsable, string? error) =>
            gatewayServiceMock
                .Setup(g => g.GetPostageBatchAsync(batchId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PostageBatchResponse(
                    new PostageBatch(
                        batchId,
                        BzzValue.FromPlurString("414720000"),
                        123456,
                        BatchDepth,
                        true,
                        true,
                        isUsable,
                        "my-label",
                        batchTtl,
                        0),
                    error));

        private void VerifyBoughtBatch(string? label, Times times) =>
            gatewayServiceMock.Verify(
                g => g.BuyPostageBatchAsync(
                    PostageBatch.CalculateAmount(chainPrice, batchTtl),
                    BatchDepth,
                    label,
                    null,
                    null,
                    null,
                    It.IsAny<Action?>(),
                    It.IsAny<Action<PostageBatchId>?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<CancellationToken>()),
                times);

        private async Task<string> WriteSourceFileAsync(string relativePath, int size)
        {
            var filePath = tempDirectory.GetPath(relativePath);
            await File.WriteAllBytesAsync(filePath, Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray());
            return filePath;
        }
    }
}
