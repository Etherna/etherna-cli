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
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Services
{
    internal sealed class AuthenticationService(
        IEthernaOpenIdConnectClient ethernaOpenIdConnectClient,
        IEthernaSignInService ethernaSignInService,
        IIoService ioService,
        AuthenticationServiceOptions options)
        : IAuthenticationService
    {
        // Methods.
        public async Task SignInAsync()
        {
            // Read the api key from its file.
            var apiKey = options.ApiKey;
            if (options.ApiKeyFilePath is not null)
            {
                if (!File.Exists(options.ApiKeyFilePath))
                    throw new ArgumentException($"Api key file \"{options.ApiKeyFilePath}\" does not exist");

                apiKey = (await File.ReadAllTextAsync(options.ApiKeyFilePath)).Trim();
            }

            try
            {
                if (apiKey is null) //"code" grant flow
                    await ethernaSignInService.SignInAsync();
                else //"password" grant flow
                    await ethernaSignInService.SignInAsync(apiKey);
            }
            catch (InvalidOperationException)
            {
                ioService.WriteErrorLine("Error during authentication.");
                throw;
            }
            catch (Win32Exception)
            {
                ioService.WriteErrorLine("Error opening browser on local system. Try to authenticate with API key.");
                throw;
            }

            // Get info from authenticated user.
            var userName = await ethernaOpenIdConnectClient.GetUsernameAsync();

            ioService.WriteLine($"User {userName} authenticated");
        }
    }
}