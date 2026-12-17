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
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    public class CreateCommandTest
    {
        // Consts.
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";
        private const string TxHashString = "0x9d0ffa0b3ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e51";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly PostageBatchId batchId = new(BatchIdString);
        private readonly BzzValue chainPrice = BzzValue.FromPlurString("24000");
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly List<CommandResult> reportedResults = [];
        private readonly Mock<IResultReporterService> resultReporterServiceMock = new();

        // Constructor.
        public CreateCommandTest()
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
            resultReporterServiceMock
                .Setup(r => r.ReportResultAsync(It.IsAny<CommandResult>()))
                .Callback<CommandResult>(reportedResults.Add);
        }

        // Tests.
        [Fact]
        public void Description_DescribesTheCommand()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("Create a new postage batch", command.Description);
            Assert.Equal("", command.CommandArgsHelpString);
        }

        [Fact]
        public async Task RunAsync_BuysABatchWithTheAmountGivingTheAskedTtl()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-t", "30", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            VerifyBoughtBatch(PostageBatch.CalculateAmount(chainPrice, TimeSpan.FromDays(30)), 20, null);
        }

        [Fact]
        public async Task RunAsync_BuysABatchWithTheGivenAmount()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            VerifyBoughtBatch(BzzValue.FromPlurString("414720000"), 20, null);
            gatewayServiceMock.Verify(g => g.GetChainStateAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_BuysABatchWithTheGivenLabel()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20", "-l", "my-label"], TestContext.Current.CancellationToken);

            // Assert.
            VerifyBoughtBatch(BzzValue.FromPlurString("414720000"), 20, "my-label");
        }

        [Fact]
        public async Task RunAsync_PrintsTheIdOfTheBatch()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine($"Postage batch id: {BatchIdString}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_PrintsTheProgressOfThePurchase()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.Write("Waiting for batch created... (it may take a while)"), Times.Once);
            ioServiceMock.Verify(io => io.Write("Waiting for batch being usable... (it may take a while)"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine(". Done"), Times.Exactly(2));
        }

        [Fact]
        public async Task RunAsync_ReportsABatchBoughtThatFailsToBecomeUsable()
        {
            // Setup.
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
                    Action? _, Action<PostageBatchId>? onBatchCreated,
                    Action? _, Action? _, CancellationToken _) => onBatchCreated?.Invoke(batchId))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<HttpRequestException>(
                () => command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken));
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);

            //the batch is paid: its id is not lost
            Assert.Equal(batchId, reportedResult.PostageBatchId);
        }

        [Fact]
        public async Task RunAsync_ReportsAPurchaseThatFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.GetChainStateAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<HttpRequestException>(
                () => command.RunAsync(["-t", "30", "-d", "20"], TestContext.Current.CancellationToken));
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);
            Assert.Null(reportedResult.PostageBatchId);
        }

        [Fact]
        public async Task RunAsync_ReportsTheBatchCreated()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Created, reportedResult.Outcome);
            Assert.Null(reportedResult.Exception);
            Assert.Equal(batchId, reportedResult.PostageBatchId);
            Assert.Null(reportedResult.Reference);
            Assert.Null(reportedResult.Source);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RunAsync_StartsTheReportBeforeAnythingElse()
        {
            // Setup.
            //the output of the results can't be written: no batch is bought for a run without results
            resultReporterServiceMock
                .Setup(r => r.StartReportAsync())
                .ThrowsAsync(new DirectoryNotFoundException("no such directory"));
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<DirectoryNotFoundException>(
                () => command.RunAsync(["-a", "414720000", "-d", "20"], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            gatewayServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnArg()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(
                () => command.RunAsync(["-a", "414720000", "-d", "20", "unexpected"], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        // Helpers.
        private CreateCommand BuildCommand() =>
            CommandFactory.Create<CreateCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
                services.AddSingleton(resultReporterServiceMock.Object);
            });

        private void VerifyBoughtBatch(BzzValue amount, int depth, string? label) =>
            gatewayServiceMock.Verify(
                g => g.BuyPostageBatchAsync(
                    amount,
                    depth,
                    label,
                    null,
                    null,
                    null,
                    It.IsAny<Action?>(),
                    It.IsAny<Action<PostageBatchId>?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<Action?>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);
    }
}
