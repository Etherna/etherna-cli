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

using Etherna.Authentication;
using Etherna.Authentication.Native;
using Etherna.CliHelper.Services;
using Moq;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Services
{
    public class AuthenticationServiceTest
    {
        // Fields.
        private readonly Mock<IEthernaOpenIdConnectClient> ethernaOpenIdConnectClientMock = new();
        private readonly Mock<IEthernaSignInService> ethernaSignInServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();

        // Constructor.
        public AuthenticationServiceTest()
        {
            ethernaOpenIdConnectClientMock.Setup(c => c.GetUsernameAsync()).ReturnsAsync("alice");
        }

        // Tests.
        [Fact]
        public async Task SignInAsync_ReportsAFailedAuthentication()
        {
            // Setup.
            ethernaSignInServiceMock
                .Setup(s => s.SignInAsync())
                .ThrowsAsync(new InvalidOperationException("login refused"));
            var authenticationService = BuildAuthenticationService(null);

            // Assert.
            await Assert.ThrowsAsync<InvalidOperationException>(authenticationService.SignInAsync);
            ioServiceMock.Verify(io => io.WriteErrorLine("Error during authentication."), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine(It.IsAny<string?>()), Times.Never);
        }

        [Fact]
        public async Task SignInAsync_SignsInWithTheApiKey()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService("id.secret");

            // Action.
            await authenticationService.SignInAsync();

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignInAsync("id.secret"), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(), Times.Never);
        }

        [Fact]
        public async Task SignInAsync_SignsInWithTheBrowserWithoutAnApiKey()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService(null);

            // Action.
            await authenticationService.SignInAsync();

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task SignInAsync_SuggestsTheApiKeyWhenTheBrowserDoesNotOpen()
        {
            // Setup.
            ethernaSignInServiceMock
                .Setup(s => s.SignInAsync())
                .ThrowsAsync(new Win32Exception("no browser"));
            var authenticationService = BuildAuthenticationService(null);

            // Assert.
            await Assert.ThrowsAsync<Win32Exception>(authenticationService.SignInAsync);
            ioServiceMock.Verify(
                io => io.WriteErrorLine("Error opening browser on local system. Try to authenticate with API key."),
                Times.Once);
        }

        [Fact]
        public async Task SignInAsync_WritesTheNameOfTheAuthenticatedUser()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService(null);

            // Action.
            await authenticationService.SignInAsync();

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("User alice authenticated"), Times.Once);
        }

        // Helpers.
        private AuthenticationService BuildAuthenticationService(string? apiKey) =>
            new(
                ethernaOpenIdConnectClientMock.Object,
                ethernaSignInServiceMock.Object,
                ioServiceMock.Object,
                new AuthenticationServiceOptions { ApiKey = apiKey });
    }
}
