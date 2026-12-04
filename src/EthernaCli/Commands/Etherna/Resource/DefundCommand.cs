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
using Etherna.SwarmSdk;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Resource
{
    [CommandDescription("Defund resource traffic to everyone")]
    internal sealed class DefundCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService,
        ISwarmClient swarmClient)
        : CommandWithArgumentsBase<ResourceRefArguments>
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var resourceRef = Arguments.ResourceRef.Value;

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);

            // Defund resource traffic.
            IoService.WriteLine($"Defunding traffic of resource {resourceRef}...");

            //false when there is nothing to remove: the user is not funding the traffic of the resource.
            //Also in dry mode, where nothing is asked to the gateway
            if (await gatewayService.DefundResourceDownloadAsync(resourceRef, cancellationToken: cancellationToken) ||
                swarmClient.IsDryMode)
                IoService.WriteSuccessLine("Resource traffic defunded");
            else
                IoService.WriteLine("Resource traffic was not funded by the user");
        }
    }
}
