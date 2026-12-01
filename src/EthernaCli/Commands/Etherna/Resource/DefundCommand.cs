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

using Etherna.CliHelper.Commands.Models;
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using System;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    internal sealed class DefundCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService,
        ISwarmClient swarmClient)
        : CommandBase
    {
        // Properties.
        public override ResourceRefArguments Arguments { get; } = new();
        public override string Description => "Defund resource traffic to everyone";

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var resourceRef = Arguments.ResourceRef.Value;

            // Authenticate user.
            await authService.SignInAsync();

            // Defund resource traffic.
            IoService.WriteLine($"Defunding traffic of resource {resourceRef}...");

            //false when there is nothing to remove: the user is not funding the traffic of the resource.
            //Also in dry mode, where nothing is asked to the gateway
            IoService.WriteLine(await gatewayService.DefundResourceDownloadAsync(resourceRef) || swarmClient.IsDryMode
                ? "Resource traffic defunded"
                : "Resource traffic was not funded by the user");
        }
    }
}
