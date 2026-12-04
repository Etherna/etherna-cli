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
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    public class InfoCommandTest
    {
        // Consts.
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";

        // Fields.
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly PostageBatch postageBatch = new(
            new PostageBatchId(BatchIdString),
            BzzValue.FromPlurString("414720000"),
            123456,
            20,
            true,
            true,
            true,
            "my-label",
            TimeSpan.FromDays(30),
            12);
        private readonly List<string?> writtenLines = [];

        // Constructor.
        public InfoCommandTest()
        {
            ioServiceMock.Setup(io => io.WriteLine(It.IsAny<string?>(), false))
                .Callback<string?, bool>((line, _) => writtenLines.Add(line));
        }

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksThePostageBatchId()
        {
            // Setup.
            var command = BuildCommand(gatewayServiceMock.Object);

            // Assert.
            Assert.Equal("POSTAGE_ID", command.CommandArgsHelpString);
            Assert.Equal("Get info about a postage batch", command.Description);
        }

        [Fact]
        public async Task RunAsync_PrintsThePostageBatchAsJson()
        {
            // Setup.
            SetupPostageBatch(new PostageBatchResponse(postageBatch, null));
            var command = BuildCommand(gatewayServiceMock.Object);

            // Action.
            await command.RunAsync([BatchIdString], TestContext.Current.CancellationToken);

            // Assert.
            using var json = JsonDocument.Parse(Assert.Single(writtenLines, l => l is not null && l.StartsWith('{'))!);
            var root = json.RootElement;
            Assert.Equal(BatchIdString, root.GetProperty("Id").GetString());
            Assert.Equal("414720000", root.GetProperty("Amount").GetString());
            Assert.Equal(123456UL, root.GetProperty("BlockNumber").GetUInt64());
            Assert.Equal(20, root.GetProperty("Depth").GetInt32());
            Assert.True(root.GetProperty("Exists").GetBoolean());
            Assert.True(root.GetProperty("IsImmutable").GetBoolean());
            Assert.True(root.GetProperty("IsUsable").GetBoolean());
            Assert.Equal("my-label", root.GetProperty("Label").GetString());
            Assert.Equal("30.00:00:00", root.GetProperty("Ttl").GetString());
            Assert.Equal(12U, root.GetProperty("Utilization").GetUInt32());
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task RunAsync_PrintsThatABatchUnknownToTheNodeIsNotFound(SwarmClients apiCompatibility)
        {
            // Setup.
            var gatewayService = FakeNode.BuildGatewayService(
                apiCompatibility,
                HttpStatusCode.NotFound,
                """{"code":404,"message":"issuer does not exist"}""");
            var command = BuildCommand(gatewayService);

            // Action.
            await command.RunAsync([BatchIdString], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Postage batch not found.", false), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ReportsABatchTheGatewayDidNotReadLive()
        {
            // Setup.
            SetupPostageBatch(new PostageBatchResponse(postageBatch, "owner node unreachable"));
            var command = BuildCommand(gatewayServiceMock.Object);

            // Action.
            await command.RunAsync([BatchIdString], TestContext.Current.CancellationToken);

            // Assert.
            Assert.Single(writtenLines, l => l is not null && l.StartsWith('{'));
            ioServiceMock.Verify(
                io => io.WriteErrorLine(It.Is<string>(e => e.Contains("owner node unreachable"))),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsAnErrorOfTheNodeThatIsNotANotFound()
        {
            // Setup.
            var gatewayService = FakeNode.BuildGatewayService(
                SwarmClients.Beehive,
                HttpStatusCode.InternalServerError,
                """{"code":500,"message":"internal server error"}""");
            var command = BuildCommand(gatewayService);

            // Assert.
            var exception = await Assert.ThrowsAnyAsync<SwarmSdkApiException>(() => command.RunAsync([BatchIdString], TestContext.Current.CancellationToken));
            Assert.Equal(500, exception.StatusCode);
            ioServiceMock.Verify(io => io.WriteLine("Postage batch not found.", false), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsTheErrorsOfTheGateway()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.GetPostageBatchAsync(It.IsAny<PostageBatchId>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand(gatewayServiceMock.Object);

            // Assert.
            await Assert.ThrowsAsync<HttpRequestException>(() => command.RunAsync([BatchIdString], TestContext.Current.CancellationToken));
            ioServiceMock.Verify(io => io.WriteLine("Postage batch not found.", false), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithABatchIdNotValid()
        {
            // Setup.
            var command = BuildCommand(gatewayServiceMock.Object);

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(["not-a-batch-id"], TestContext.Current.CancellationToken));
            Assert.Equal("info: 'not-a-batch-id' is not a valid postagebatchid for POSTAGE_ID.", exception.Message);
            gatewayServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task RunAsync_ThrowsWithMoreThanOneBatchId()
        {
            // Setup.
            var command = BuildCommand(gatewayServiceMock.Object);

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync([BatchIdString, BatchIdString], TestContext.Current.CancellationToken));
        }

        // Helpers.
        //no authentication service is registered: the command reads the batch as an anonymous user
        private InfoCommand BuildCommand(IGatewayService gatewayService) =>
            CommandFactory.Create<InfoCommand>(
                ioServiceMock.Object,
                services => services.AddSingleton(gatewayService));

        private void SetupPostageBatch(PostageBatchResponse response) =>
            gatewayServiceMock
                .Setup(g => g.GetPostageBatchAsync(new PostageBatchId(BatchIdString), It.IsAny<CancellationToken>()))
                .ReturnsAsync(response);
    }
}
