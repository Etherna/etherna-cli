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
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Resource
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

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("RESOURCE_REF", command.CommandArgsHelpString);
            Assert.Equal("Fund resource traffic to everyone", command.Description);
        }

        [Fact]
        public async Task RunAsync_FundsTheTrafficWithoutPinning()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([ReferenceString], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.FundResourceDownloadAsync(reference, It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.VerifyNoOtherCalls();
            ioServiceMock.Verify(io => io.WriteLine($"Funding traffic of resource {ReferenceString}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic funded"), Times.Once);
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
        public async Task RunAsync_ThrowsWhenTheFundingFails()
        {
            // Setup.
            gatewayServiceMock
                .Setup(g => g.FundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<HttpRequestException>(() => command.RunAsync([ReferenceString], TestContext.Current.CancellationToken));
            Assert.Equal("gateway unavailable", exception.Message);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic funded"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAResourceNotValid()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(["not-a-reference"], TestContext.Current.CancellationToken));
            Assert.Equal("fund: 'not-a-reference' is not valid for RESOURCE_REF reference.", exception.Message);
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
        private FundCommand BuildCommand() =>
            CommandFactory.Create<FundCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton(gatewayServiceMock.Object);
            });
    }
}
