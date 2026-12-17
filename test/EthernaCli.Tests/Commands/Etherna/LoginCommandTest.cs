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
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna
{
    public class LoginCommandTest
    {
        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Fact]
        public async Task RunAsync_LogsInTheUserWithoutArgs()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.LogInAsync(It.IsAny<CancellationToken>()), Times.Once);
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Logged in: the next commands use this session"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnArg()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(
                () => command.RunAsync(["unexpected"], TestContext.Current.CancellationToken));
            authServiceMock.VerifyNoOtherCalls();
        }

        // Helpers.
        private LoginCommand BuildCommand() =>
            CommandFactory.Create<LoginCommand>(ioServiceMock.Object, services =>
                services.AddSingleton(authServiceMock.Object));
    }
}
