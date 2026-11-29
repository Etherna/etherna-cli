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
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    public class FundCommandTest
    {
        // Consts.
        private const string ReferenceString = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly SwarmReference reference = new(ReferenceString);

        // Constructor.
        public FundCommandTest()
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
            Assert.Equal("RESOURCE_ID", command.CommandArgsHelpString);
            Assert.Equal("Fund resource budget", command.Description);
        }

        [Fact]
        public async Task RunAsync_DoesNotReportAsFundedAResourceTheGatewayDidNotPin()
        {
            // Setup.
            //the gateway doesn't find the resource
            gatewayServiceMock
                .Setup(g => g.CreatePinAsync(
                    It.IsAny<SwarmReference>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync(["-p", ReferenceString]));
            Assert.Equal($"Can't fund resource {ReferenceString}", exception.Message);
            ioServiceMock.Verify(io => io.WriteLine("Resource pinning funded"), Times.Never);
            ioServiceMock.Verify(
                io => io.WriteErrorLine("Error funding resource pinning: the gateway doesn't find the resource"),
                Times.Once);
        }

        [Theory]
        [InlineData("-pt")]
        [InlineData("--pin", "--traffic")]
        public async Task RunAsync_FundsBothThePinningAndTheTraffic(params string[] options)
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([.. options, ReferenceString]);

            // Assert.
            VerifyFundedPinning(Times.Once());
            VerifyFundedTraffic(Times.Once());
        }

        [Fact]
        public async Task RunAsync_FundsThePinning()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-p", ReferenceString]);

            // Assert.
            VerifyFundedPinning(Times.Once());
            VerifyFundedTraffic(Times.Never());
            ioServiceMock.Verify(io => io.WriteLine($"Funding resource {ReferenceString}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resource pinning funded"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_FundsTheTraffic()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-t", ReferenceString]);

            // Assert.
            VerifyFundedPinning(Times.Never());
            VerifyFundedTraffic(Times.Once());
            ioServiceMock.Verify(io => io.WriteLine("Resource traffic funded"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_FundsTheTrafficAlsoWhenThePinningFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.CreatePinAsync(
                    It.IsAny<SwarmReference>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Action.
            var exception = await Record.ExceptionAsync(() => command.RunAsync(["-pt", ReferenceString]));

            // Assert.
            Assert.IsType<InvalidOperationException>(exception);
            VerifyFundedTraffic(Times.Once());
            ioServiceMock.Verify(io => io.WriteErrorLine("Error funding resource pinning"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine("Resource pinning funded"), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("Resource traffic funded"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-p", ReferenceString]);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Once);
        }

        [Theory]
        [InlineData("-p", "Error funding resource pinning")]
        [InlineData("-t", "Error funding resource traffic")]
        public async Task RunAsync_ThrowsWhenTheFundingFails(string option, string expectedError)
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.CreatePinAsync(
                    It.IsAny<SwarmReference>(),
                    It.IsAny<RedundancyLevel?>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            gatewayServiceMock
                .Setup(g => g.FundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync([option, ReferenceString]));
            Assert.Equal($"Can't fund resource {ReferenceString}", exception.Message);
            ioServiceMock.Verify(io => io.WriteErrorLine(expectedError), Times.Once);
        }

        [Theory]
        [InlineData("-p")]
        [InlineData("-p", ReferenceString, ReferenceString)]
        public async Task RunAsync_ThrowsWithoutExactlyOneResource(params string[] args)
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<ArgumentException>(() => command.RunAsync(args));
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        // Helpers.
        private FundCommand BuildCommand() =>
            CommandFactory.Create<FundCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
            });

        private void VerifyFundedPinning(Times times) =>
            gatewayServiceMock.Verify(
                g => g.CreatePinAsync(reference, null, It.IsAny<CancellationToken>()),
                times);

        private void VerifyFundedTraffic(Times times) =>
            gatewayServiceMock.Verify(
                g => g.FundResourceDownloadAsync(reference, It.IsAny<CancellationToken>()),
                times);
    }
}
