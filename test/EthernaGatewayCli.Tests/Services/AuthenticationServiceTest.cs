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
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Services
{
    public sealed class AuthenticationServiceTest : IDisposable
    {
        // Fields.
        private readonly Mock<IEthernaOpenIdConnectClient> ethernaOpenIdConnectClientMock = new();
        private readonly Mock<IEthernaSignInService> ethernaSignInServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly TempDirectory tempDirectory = new();

        // Constructor and dispose.
        public AuthenticationServiceTest()
        {
            ethernaOpenIdConnectClientMock.Setup(c => c.GetUsernameAsync()).ReturnsAsync("alice");
        }

        public void Dispose() => tempDirectory.Dispose();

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

        [Theory]
        [InlineData("id.secret")]
        [InlineData("id.secret\n")]
        [InlineData("  id.secret\r\n\n")]
        public async Task SignInAsync_SignsInWithTheApiKeyReadFromItsFile(string fileContent)
        {
            // Setup.
            var apiKeyFilePath = tempDirectory.GetPath("key.txt");
            await File.WriteAllTextAsync(apiKeyFilePath, fileContent);
            var authenticationService = BuildAuthenticationService(null, apiKeyFilePath);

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

        [Theory]
        [InlineData("missing.txt")]
        [InlineData("")] //the directory itself
        public async Task SignInAsync_ThrowsWhenTheApiKeyFileDoesNotExist(string fileName)
        {
            // Setup.
            var apiKeyFilePath = tempDirectory.GetPath(fileName);
            var authenticationService = BuildAuthenticationService(null, apiKeyFilePath);

            // Assert.
            var exception = await Assert.ThrowsAsync<ArgumentException>(authenticationService.SignInAsync);
            Assert.Equal($"Api key file \"{apiKeyFilePath}\" does not exist", exception.Message);
            ethernaSignInServiceMock.VerifyNoOtherCalls();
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
        private AuthenticationService BuildAuthenticationService(string? apiKey, string? apiKeyFilePath = null) =>
            new(
                ethernaOpenIdConnectClientMock.Object,
                ethernaSignInServiceMock.Object,
                ioServiceMock.Object,
                new AuthenticationServiceOptions { ApiKey = apiKey, ApiKeyFilePath = apiKeyFilePath });
    }
}
