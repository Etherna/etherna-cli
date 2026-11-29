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
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna
{
    public class DownloadCommandTest
    {
        // Consts.
        private const string Reference = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksTheResource()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("RESOURCE", command.CommandArgsHelpString);
            Assert.Equal("Download a resource from Swarm", command.Description);
        }

        [Fact]
        public async Task RunAsync_DoesNotSignInAnAnonymousUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await Record.ExceptionAsync(() => command.RunAsync(["--anon", Reference]));

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Never);
        }

        [Fact]
        public async Task RunAsync_IsImplemented()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            var exception = await Record.ExceptionAsync(() => command.RunAsync(["--anon", Reference]));

            // Assert.
            Assert.IsNotType<NotImplementedException>(exception);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await Record.ExceptionAsync(() => command.RunAsync([Reference]));

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(), Times.Once);
        }

        // Helpers.
        private DownloadCommand BuildCommand() =>
            CommandFactory.Create<DownloadCommand>(
                ioServiceMock.Object,
                services => services.AddSingleton(authServiceMock.Object));
    }
}
