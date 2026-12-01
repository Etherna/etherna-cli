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
    internal sealed class PinCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService,
        ISwarmClient swarmClient)
        : CommandBase
    {
        // Properties.
        public override ResourceRefArguments Arguments { get; } = new();
        public override string Description => "Pin resource on gateway";

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var resourceRef = Arguments.ResourceRef.Value;

            // Authenticate user.
            await authService.SignInAsync();

            // Pin resource.
            IoService.WriteLine($"Pinning resource {resourceRef}...");

            //false when the gateway doesn't find the resource, and in dry mode, where nothing is asked to it
            if (!await gatewayService.CreatePinAsync(resourceRef) && !swarmClient.IsDryMode)
                throw new InvalidOperationException(
                    $"Can't pin resource {resourceRef}: the gateway doesn't find it");

            IoService.WriteLine("Resource pinned");
        }
    }
}
