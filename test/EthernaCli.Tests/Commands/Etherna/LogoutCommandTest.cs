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

using Etherna.Authentication.Native;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna
{
    public class LogoutCommandTest
    {
        // Fields.
        private readonly Mock<IEthernaSignInService> ethernaSignInServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Fact]
        public async Task RunAsync_EndsTheSavedSession()
        {
            // Setup.
            SetupSavedSession(true);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([], TestContext.Current.CancellationToken);

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignOutAsync(It.IsAny<CancellationToken>()), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Logged out"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_ReportsASessionTheSsoDidNotRevoke()
        {
            // Setup.
            SetupSavedSession(false);
            var command = BuildCommand();

            // Action.
            await command.RunAsync([], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteSuccessLine("Logged out, but the SSO couldn't revoke the session: it ends when it expires"),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Logged out"), Times.Never);
        }

        [Fact]
        public async Task RunAsync_SignsOutNothingWithoutASavedSession()
        {
            // Setup.
            var command = BuildCommand();

            // Action.
            await command.RunAsync([], TestContext.Current.CancellationToken);

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignOutAsync(It.IsAny<CancellationToken>()), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("No session to log out"), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithAnArg()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(
                () => command.RunAsync(["unexpected"], TestContext.Current.CancellationToken));
            ethernaSignInServiceMock.VerifyNoOtherCalls();
        }

        // Helpers.
        private LogoutCommand BuildCommand() =>
            CommandFactory.Create<LogoutCommand>(ioServiceMock.Object, services =>
                services.AddSingleton(ethernaSignInServiceMock.Object));

        private void SetupSavedSession(bool isRevokedAtSignOut)
        {
            ethernaSignInServiceMock
                .Setup(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            ethernaSignInServiceMock
                .Setup(s => s.SignOutAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(isRevokedAtSignOut);
        }
    }
}
