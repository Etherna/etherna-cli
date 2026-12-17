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

using Etherna.Authentication;
using Etherna.Authentication.Native;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Exceptions;
using Moq;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Services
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
            ethernaOpenIdConnectClientMock
                .Setup(c => c.GetUsernameAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync("alice");
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Theory]
        [InlineData(null)]
        [InlineData("id.secret")]
        public async Task LogInAsync_SavesANewSignIn(string? apiKey)
        {
            // Setup.
            //a saved session that a login doesn't reuse
            ethernaSignInServiceMock
                .Setup(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            var authenticationService = BuildAuthenticationService(apiKey);

            // Action.
            await authenticationService.LogInAsync(TestContext.Current.CancellationToken);

            // Assert.
            if (apiKey is null)
                ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
            else
                ethernaSignInServiceMock.Verify(s => s.SignInAsync(apiKey, It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SaveSessionAsync(It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("User alice authenticated"), Times.Once);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("id.secret")]
        public async Task SignInAsync_HandsTheCancellationTokenToTheSignIn(string? apiKey)
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            var authenticationService = BuildAuthenticationService(apiKey);

            // Action.
            await authenticationService.SignInAsync(cancellation.Token);

            // Assert.
            if (apiKey is null)
            {
                ethernaSignInServiceMock.Verify(s => s.TryRestoreSessionAsync(cancellation.Token), Times.Once);
                ethernaSignInServiceMock.Verify(s => s.SignInAsync(cancellation.Token), Times.Once);
            }
            else
                ethernaSignInServiceMock.Verify(s => s.SignInAsync(apiKey, cancellation.Token), Times.Once);
            ethernaOpenIdConnectClientMock.Verify(c => c.GetUsernameAsync(cancellation.Token), Times.Once);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("id.secret")]
        public async Task SignInAsync_ReportsAFailedSignInByItsMessage(string? apiKey)
        {
            // Setup.
            var signInFailure = new InvalidOperationException(
                "Error during authentication: Failed to open the system browser: the browser opener exited with code 3. If a browser is not available in this environment, sign in with an API key instead.");
            ethernaSignInServiceMock
                .Setup(s => s.SignInAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(signInFailure);
            ethernaSignInServiceMock
                .Setup(s => s.SignInAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(signInFailure);
            var authenticationService = BuildAuthenticationService(apiKey);

            // Assert.
            //without a browser the program says how to give the api key, which a user who gave it knows
            var exception = await Assert.ThrowsAsync<SignInException>(
                () => authenticationService.SignInAsync(TestContext.Current.CancellationToken));
            Assert.Equal(
                apiKey is null
                    ? $"{signInFailure.Message}\nWithout a browser, sign in with --api-key or --api-key-file, and keep the session with 'etherna login'."
                    : signInFailure.Message,
                exception.Message);
            Assert.Same(signInFailure, exception.InnerException);
            ioServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task SignInAsync_RestoresTheSavedSession()
        {
            // Setup.
            ethernaSignInServiceMock
                .Setup(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            var authenticationService = BuildAuthenticationService(null);

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            ioServiceMock.Verify(io => io.WriteLine("User alice authenticated with the saved session"), Times.Once);
        }

        [Fact]
        public async Task SignInAsync_SignsInWithTheApiKey()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService("id.secret");

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignInAsync("id.secret", It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData("id.secret")]
        [InlineData("id.secret\n")]
        [InlineData("  id.secret\r\n\n")]
        public async Task SignInAsync_SignsInWithTheApiKeyReadFromItsFile(string fileContent)
        {
            // Setup.
            var apiKeyFilePath = tempDirectory.GetPath("key.txt");
            await File.WriteAllTextAsync(apiKeyFilePath, fileContent, TestContext.Current.CancellationToken);
            var authenticationService = BuildAuthenticationService(null, apiKeyFilePath);

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

            // Assert.
            ethernaSignInServiceMock.Verify(s => s.SignInAsync("id.secret", It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SignInAsync_SignsInWithTheBrowserWithoutAnApiKeyNorASavedSession()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService(null);

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

            // Assert.
            //the sign in of a command is not saved
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.SignInAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            ethernaSignInServiceMock.Verify(s => s.SaveSessionAsync(It.IsAny<CancellationToken>()), Times.Never);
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
            var exception = await Assert.ThrowsAsync<CommandLineException>(
                () => authenticationService.SignInAsync(TestContext.Current.CancellationToken));
            Assert.Equal($"Api key file \"{apiKeyFilePath}\" does not exist", exception.Message);
            ethernaSignInServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task SignInAsync_UsesTheApiKeyInPlaceOfTheSavedSession()
        {
            // Setup.
            ethernaSignInServiceMock
                .Setup(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            var authenticationService = BuildAuthenticationService("id.secret");

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

            // Assert.
            //the saved session is left as it is
            ethernaSignInServiceMock.Verify(s => s.SignInAsync("id.secret", It.IsAny<CancellationToken>()), Times.Once);
            ethernaSignInServiceMock.Verify(s => s.TryRestoreSessionAsync(It.IsAny<CancellationToken>()), Times.Never);
            ethernaSignInServiceMock.Verify(s => s.SaveSessionAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SignInAsync_WritesTheNameOfTheAuthenticatedUser()
        {
            // Setup.
            var authenticationService = BuildAuthenticationService(null);

            // Action.
            await authenticationService.SignInAsync(TestContext.Current.CancellationToken);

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
