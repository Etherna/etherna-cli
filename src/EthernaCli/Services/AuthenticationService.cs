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
using Etherna.CliHelper.Services;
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
        public async Task SignInAsync(CancellationToken cancellationToken = default)
        {
            // Read the api key from its file.
            var apiKey = options.ApiKey;
            if (options.ApiKeyFilePath is not null)
            {
                if (!File.Exists(options.ApiKeyFilePath))
                    throw new ArgumentException($"Api key file \"{options.ApiKeyFilePath}\" does not exist");

                apiKey = (await File.ReadAllTextAsync(options.ApiKeyFilePath, cancellationToken)).Trim();
            }

            try
            {
                if (apiKey is null) //"code" grant flow
                    await ethernaSignInService.SignInAsync(cancellationToken);
                else //"password" grant flow
                    await ethernaSignInService.SignInAsync(apiKey, cancellationToken);
            }
            catch (InvalidOperationException) //also when the browser can't be opened: the message advises the api key
            {
                ioService.WriteErrorLine("Error during authentication.");
                throw;
            }

            // Get info from authenticated user.
            var userName = await ethernaOpenIdConnectClient.GetUsernameAsync(cancellationToken);

            ioService.WriteLine($"User {userName} authenticated");
        }
    }
}