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
using Etherna.Sdk.Users.Gateway.Clients;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    public class ListCommandTest
    {
        // Consts.
        private const string FirstPinnedReference = "1111111111111111111111111111111111111111111111111111111111111111";
        private const string SecondPinnedReference = "2222222222222222222222222222222222222222222222222222222222222222";
        private const string TrafficFundedHash = "3333333333333333333333333333333333333333333333333333333333333333";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IEthernaUserGatewayClient> ethernaGatewayClientMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly Mock<ISwarmClient> swarmClientMock = new();

        // Constructor.
        public ListCommandTest()
        {
            ethernaGatewayClientMock
                .Setup(c => c.GetDownloadFundedResourcesByUserAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync([new SwarmHash(TrafficFundedHash)]);
            gatewayServiceMock
                .Setup(g => g.GetAllPinsAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync([new SwarmReference(FirstPinnedReference), new SwarmReference(SecondPinnedReference)]);
            swarmClientMock.SetupGet(c => c.ApiCompatibility).Returns(SwarmClients.Beehive);
        }

        // Tests.
        [Fact]
        public void Description_DescribesTheCommand()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("List resources", command.Description);
            Assert.Equal("", command.CommandArgsHelpString);
        }

        [Fact]
        public async Task RunAsync_ListsOnlyThePinnedResourcesOfABeeNode()
        {
            // Setup.
            swarmClientMock.SetupGet(c => c.ApiCompatibility).Returns(SwarmClients.Bee);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([]);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Pinned resources: 2"), Times.Once);
            ioServiceMock.Verify(
                io => io.WriteLine(It.Is<string?>(l => l != null && l.Contains("funded traffic"))),
                Times.Never);
            ethernaGatewayClientMock.Verify(
                c => c.GetDownloadFundedResourcesByUserAsync(It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task RunAsync_ListsTheResourcesWithoutArgs()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([]);

            // Assert.
            //a command without args is executed, it doesn't print its help
            ioServiceMock.Verify(io => io.Write(It.Is<string?>(o => o != null && o.Contains("Usage:"))), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("Pinned resources: 2"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"  {FirstPinnedReference}"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"  {SecondPinnedReference}"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resources with funded traffic: 1"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"  {TrafficFundedHash}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([]);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnArg()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(["unexpected"]));
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        // Helpers.
        private ListCommand BuildCommand() =>
            CommandFactory.Create<ListCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(ethernaGatewayClientMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
                services.AddSingleton(swarmClientMock.Object);
            });
    }
}
