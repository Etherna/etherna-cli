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
using Etherna.Sdk.Users.Gateway.Clients;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Resource
{
    [CommandDescription("List resources", PrintHelpWithNoArgs = false)]
    internal sealed class ListCommand(
        IAuthenticationService authService,
        IEthernaUserGatewayClient ethernaGatewayClient,
        IGatewayService gatewayService,
        ISwarmClient swarmClient)
        : CommandBase
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new ArgumentException("List resources doesn't receive arguments");

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);

            // List pinned resources.
            var pinnedResources = await gatewayService.GetAllPinsAsync(cancellationToken: cancellationToken);
            IoService.WriteLine($"Pinned resources: {pinnedResources.Length}", false);
            foreach (var reference in pinnedResources)
                IoService.WriteLine($"  {reference}", false);

            // List resources with funded traffic. Only the Etherna Gateway keeps them, a Bee node doesn't.
            if (swarmClient.ApiCompatibility == SwarmClients.Bee)
                return;

            var trafficFundedResources = (await ethernaGatewayClient.GetDownloadFundedResourcesByUserAsync(cancellationToken)).ToArray();
            IoService.WriteLine($"Resources with funded traffic: {trafficFundedResources.Length}", false);
            foreach (var hash in trafficFundedResources)
                IoService.WriteLine($"  {hash}", false);
        }
    }
}
