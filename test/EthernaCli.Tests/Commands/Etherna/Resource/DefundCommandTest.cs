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
    public class DefundCommandTest
    {
        // Consts.
        private const string ReferenceString = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly SwarmReference reference = new(ReferenceString);

        // Constructor.
        public DefundCommandTest()
        {
            gatewayServiceMock
                .Setup(g => g.DefundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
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
            Assert.Equal("Defund resource traffic to everyone", command.Description);
        }

        [Fact]
        public async Task RunAsync_CompletesWithoutDefundingInDryMode()
        {
            // Setup.
            var ethernaGatewayClientMock = new Mock<IEthernaUserGatewayClient>();
            ethernaGatewayClientMock.SetupGet(c => c.IsDryMode).Returns(true);
            var swarmClient = FakeNode.BuildSwarmClient(
                SwarmClients.Beehive,
                HttpStatusCode.InternalServerError,
                """{"code":500,"message":"Internal Server Error"}""",
                isDryMode: true);
            var command = BuildCommand(new GatewayService(ethernaGatewayClientMock.Object, swarmClient));

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            ethernaGatewayClientMock.Verify(
                c => c.DefundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()),
                Times.Never);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic defunded"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resource traffic was not funded by the user"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_DefundsTheTrafficWithoutUnpinning()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.DefundResourceDownloadAsync(reference, It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.VerifyNoOtherCalls();
            ioServiceMock.Verify(io => io.WriteLine($"Defunding traffic of resource {ReferenceString}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic defunded"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_DoesNotFailWhenTheUserIsNotFundingTheTraffic()
        {
            // Setup.
            //the gateway finds no funding of the user to withdraw
            gatewayServiceMock
                .Setup(g => g.DefundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Resource traffic was not funded by the user"), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic defunded"), Times.Never);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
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

        [Fact]
        public async Task RunAsync_ThrowsWhenTheDefundingFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.DefundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<HttpRequestException>(() => command.RunAsync([ReferenceString], TestContext.Current.CancellationToken));
            Assert.Equal("gateway unavailable", exception.Message);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic defunded"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAResourceNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(["not-a-reference"], TestContext.Current.CancellationToken));
            Assert.Equal("defund: 'not-a-reference' is not valid for RESOURCE_REF reference.", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData("-p")]
        [InlineData("--pin")]
        [InlineData("-t")]
        [InlineData("--traffic")]
        public async Task RunAsync_ThrowsWithAnOption(string option)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync([option, ReferenceString], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            gatewayServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task RunAsync_ThrowsWithMoreThanOneResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync([ReferenceString, ReferenceString], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        // Helpers.
        private DefundCommand BuildCommand() => BuildCommand(gatewayServiceMock.Object);

        private DefundCommand BuildCommand(IGatewayService gatewayService) =>
            CommandFactory.Create<DefundCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayService);
            });
    }
}
