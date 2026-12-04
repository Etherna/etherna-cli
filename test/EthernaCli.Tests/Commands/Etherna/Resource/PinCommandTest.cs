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
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Clients;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Resource
{
    public class PinCommandTest
    {
        // Consts.
        private const string ReferenceString = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly SwarmReference reference = new(ReferenceString);
        private readonly Mock<ISwarmClient> swarmClientMock = new();

        // Constructor.
        public PinCommandTest()
        {
            gatewayServiceMock
                .Setup(g => g.CreatePinAsync(
                    It.IsAny<SwarmReference>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
        }

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("RESOURCE_REF", command.CommandArgsHelpString);
            Assert.Equal("Pin resource on gateway", command.Description);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task RunAsync_CompletesWithoutPinningInDryMode(SwarmClients apiCompatibility)
        {
            // Setup.
            //the node fails every request: in dry mode none reaches it
            var swarmClient = FakeNode.BuildSwarmClient(
                apiCompatibility,
                HttpStatusCode.InternalServerError,
                """{"code":500,"message":"Internal Server Error"}""",
                isDryMode: true);
            var command = BuildCommand(
                new GatewayService(new Mock<IEthernaUserGatewayClient>().Object, swarmClient),
                swarmClient);

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource pinned"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_PinsTheResourceWithoutFundingTheTraffic()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.CreatePinAsync(reference, null, It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.VerifyNoOtherCalls();
            ioServiceMock.Verify(io => io.WriteLine($"Pinning resource {ReferenceString}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource pinned"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task RunAsync_ThrowsWhenTheNodeDoesNotFindTheResource(SwarmClients apiCompatibility)
        {
            // Setup.
            var gatewayService = FakeNode.BuildGatewayService(
                apiCompatibility,
                HttpStatusCode.NotFound,
                """{"code":404,"message":"Not Found"}""");
            var command = BuildCommand(gatewayService);

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync([ReferenceString], TestContext.Current.CancellationToken));
            Assert.Equal(
                $"Can't pin resource {ReferenceString}: the gateway doesn't find it",
                exception.Message);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource pinned"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWhenThePinFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.CreatePinAsync(
                    It.IsAny<SwarmReference>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<HttpRequestException>(() => command.RunAsync([ReferenceString], TestContext.Current.CancellationToken));
            Assert.Equal("gateway unavailable", exception.Message);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource pinned"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAResourceNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(["not-a-reference"], TestContext.Current.CancellationToken));
            Assert.Equal("pin: 'not-a-reference' is not a valid swarmreference for RESOURCE_REF.", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithMoreThanOneResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync([ReferenceString, ReferenceString], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        // Helpers.
        private PinCommand BuildCommand() => BuildCommand(gatewayServiceMock.Object);

        private PinCommand BuildCommand(IGatewayService gatewayService, ISwarmClient? swarmClient = null) =>
            CommandFactory.Create<PinCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayService);
                services.AddSingleton(swarmClient ?? swarmClientMock.Object);
            });
    }
}
