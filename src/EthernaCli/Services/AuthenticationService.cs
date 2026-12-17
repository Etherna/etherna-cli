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
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Services
{
    internal sealed class AuthenticationService(
        IEthernaOpenIdConnectClient ethernaOpenIdConnectClient,
        IEthernaSignInService ethernaSignInService,
        IIoService ioService,
        AuthenticationServiceOptions options)
        : IAuthenticationService
    {
        // Methods.
        public async Task LogInAsync(CancellationToken cancellationToken = default)
        {
            await SignInNewSessionAsync(await ReadApiKeyAsync(cancellationToken), cancellationToken);
            await ethernaSignInService.SaveSessionAsync(cancellationToken);

            var userName = await ethernaOpenIdConnectClient.GetUsernameAsync(cancellationToken);
            ioService.WriteLine($"User {userName} authenticated");
        }

        public async Task SignInAsync(CancellationToken cancellationToken = default)
        {
            //an api key given to the command is used in place of the saved session, which is left as it is
            var apiKey = await ReadApiKeyAsync(cancellationToken);
            var isSessionRestored =
                apiKey is null && await ethernaSignInService.TryRestoreSessionAsync(cancellationToken);
            if (!isSessionRestored)
                await SignInNewSessionAsync(apiKey, cancellationToken);

            // Get info from authenticated user.
            var userName = await ethernaOpenIdConnectClient.GetUsernameAsync(cancellationToken);

            ioService.WriteLine(isSessionRestored
                ? $"User {userName} authenticated with the saved session"
                : $"User {userName} authenticated");
        }

        // Helpers.
        private async Task<string?> ReadApiKeyAsync(CancellationToken cancellationToken)
        {
            if (options.ApiKeyFilePath is null)
                return options.ApiKey;

            if (!File.Exists(options.ApiKeyFilePath))
                throw new CommandLineException($"Api key file \"{options.ApiKeyFilePath}\" does not exist");

            return (await File.ReadAllTextAsync(options.ApiKeyFilePath, cancellationToken)).Trim();
        }

        private async Task SignInNewSessionAsync(string? apiKey, CancellationToken cancellationToken)
        {
            try
            {
                if (apiKey is null) //"code" grant flow
                    await ethernaSignInService.SignInAsync(cancellationToken);
                else //"password" grant flow
                    await ethernaSignInService.SignInAsync(apiKey, cancellationToken);
            }
            catch (InvalidOperationException e)
            {
                //the message of the library is meant for the user, and advises the api key when no browser can be
                //opened: the program says how to give it
                throw new SignInException(
                    apiKey is null
                        ? $"""
                           {e.Message}
                           Without a browser, sign in with --api-key or --api-key-file, and keep the session with 'etherna login'.
                           """
                        : e.Message,
                    e);
            }
        }
    }
}