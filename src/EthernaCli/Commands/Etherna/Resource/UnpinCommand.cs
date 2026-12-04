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

using Etherna.CliHelper.Commands.Models;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Exceptions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Resource
{
    [CommandDescription("Unpin resource on gateway")]
    internal sealed class UnpinCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService)
        : CommandWithArgumentsBase<ResourceRefArguments>
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var resourceRef = Arguments.ResourceRef.Value;

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);

            // Unpin resource.
            IoService.WriteLine($"Unpinning resource {resourceRef}...");
            try
            {
                await gatewayService.DeletePinAsync(resourceRef, cancellationToken: cancellationToken);
                IoService.WriteSuccessLine("Resource unpinned");
            }
            catch (SwarmSdkApiException e) when (e.StatusCode == 404)
            {
                //nothing to remove: the user is not pinning the resource
                IoService.WriteLine("Resource was not pinned by the user");
            }
        }
    }
}
