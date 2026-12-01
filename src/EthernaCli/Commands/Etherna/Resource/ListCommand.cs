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
using Etherna.Sdk.Users.Gateway.Clients;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    internal sealed class ListCommand(
        IAuthenticationService authService,
        IEthernaUserGatewayClient ethernaGatewayClient,
        IGatewayService gatewayService,
        ISwarmClient swarmClient)
        : CommandBase
    {
        // Properties.
        public override string Description => "List resources";
        public override bool PrintHelpWithNoArgs => false;

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new ArgumentException("List resources doesn't receive arguments");

            // Authenticate user.
            await authService.SignInAsync();

            // List pinned resources.
            var pinnedResources = await gatewayService.GetAllPinsAsync();
            IoService.WriteLine($"Pinned resources: {pinnedResources.Length}");
            foreach (var reference in pinnedResources)
                IoService.WriteLine($"  {reference}");

            // List resources with funded traffic. Only the Etherna Gateway keeps them, a Bee node doesn't.
            if (swarmClient.ApiCompatibility == SwarmClients.Bee)
                return;

            var trafficFundedResources = (await ethernaGatewayClient.GetDownloadFundedResourcesByUserAsync()).ToArray();
            IoService.WriteLine($"Resources with funded traffic: {trafficFundedResources.Length}");
            foreach (var hash in trafficFundedResources)
                IoService.WriteLine($"  {hash}");
        }
    }
}
