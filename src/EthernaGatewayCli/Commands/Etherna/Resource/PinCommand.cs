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
using System;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    internal sealed class PinCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService)
        : CommandBase
    {
        // Properties.
        public override string CommandArgsHelpString => "RESOURCE_ID";
        public override string Description => "Pin resource on gateway";

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 1)
                throw new ArgumentException("Pin resource requires exactly 1 argument");
            var resourceHash = commandArgs[0];

            // Authenticate user.
            await authService.SignInAsync();

            // Pin resource.
            IoService.WriteLine($"Pinning resource {resourceHash}...");

            //false when the gateway doesn't find the resource
            if (!await gatewayService.CreatePinAsync(resourceHash))
                throw new InvalidOperationException(
                    $"Can't pin resource {resourceHash}: the gateway doesn't find it");

            IoService.WriteLine("Resource pinned");
        }
    }
}
