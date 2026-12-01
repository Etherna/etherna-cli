// Copyright 2024-present Etherna SA
// This file is part of Etherna Gateway CLI.
// 
// Etherna Gateway CLI is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation,
// either version 3 of the License, or (at your option) any later version.
// 
// Etherna Gateway CLI is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License along with Etherna Gateway CLI.
// If not, see <https://www.gnu.org/licenses/>.

using Etherna.CliHelper.Services;
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using Etherna.SwarmSdk.Exceptions;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    public class UnpinCommandTest
    {
        // Consts.
        private const string ReferenceString = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly SwarmReference reference = new(ReferenceString);

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("RESOURCE_REF", command.CommandArgsHelpString);
            Assert.Equal("Unpin resource on gateway", command.Description);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task RunAsync_DoesNotFailWhenTheUserIsNotPinningTheResource(SwarmClients apiCompatibility)
        {
            // Setup.
            //the node finds no pin of the user to remove
            var gatewayService = FakeNode.BuildGatewayService(
                apiCompatibility,
                HttpStatusCode.NotFound,
                """{"code":404,"message":"Not Found"}""");
            var command = BuildCommand(gatewayService);

            // Action.
            await command.RunAsync([ReferenceString]);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Resource was not pinned by the user"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resource unpinned"), Times.Never);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString]);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Once);
        }

        [Theory]
        [InlineData(SwarmClients.Bee)]
        [InlineData(SwarmClients.Beehive)]
        public async Task RunAsync_ThrowsWhenTheNodeFailsToUnpin(SwarmClients apiCompatibility)
        {
            // Setup.
            //an error of the node that is not a pin not found
            var gatewayService = FakeNode.BuildGatewayService(
                apiCompatibility,
                HttpStatusCode.InternalServerError,
                """{"code":500,"message":"Internal Server Error"}""");
            var command = BuildCommand(gatewayService);

            // Assert.
            var exception = await Assert.ThrowsAnyAsync<SwarmSdkApiException>(
                () => command.RunAsync([ReferenceString]));
            Assert.Equal(500, exception.StatusCode);
            ioServiceMock.Verify(io => io.WriteLine("Resource unpinned"), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("Resource was not pinned by the user"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAResourceNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(["not-a-reference"]));
            Assert.Equal("unpin: 'not-a-reference' is not a valid swarmreference for RESOURCE_REF.", exception.Message);
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithMoreThanOneResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync([ReferenceString, ReferenceString]));
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        [Fact]
        public async Task RunAsync_UnpinsTheResourceWithoutDefundingTheTraffic()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString]);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.DeletePinAsync(reference, It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.VerifyNoOtherCalls();
            ioServiceMock.Verify(io => io.WriteLine($"Unpinning resource {ReferenceString}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resource unpinned"), Times.Once);
        }

        // Helpers.
        private UnpinCommand BuildCommand() => BuildCommand(gatewayServiceMock.Object);

        private UnpinCommand BuildCommand(IGatewayService gatewayService) =>
            CommandFactory.Create<UnpinCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayService);
            });
    }
}
