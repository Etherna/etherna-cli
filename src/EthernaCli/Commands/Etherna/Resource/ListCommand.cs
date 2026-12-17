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

using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Commands.Models;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Resource
{
    [CommandDescription("List resources", PrintHelpWithNoArgs = false)]
    internal sealed class ListCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService)
        : CommandBase
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new CommandLineException("List resources doesn't receive arguments");

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);

            // List pinned resources.
            var pinnedResources = await gatewayService.GetAllPinsAsync(cancellationToken: cancellationToken);
            IoService.WriteDataLine($"Pinned resources: {pinnedResources.Length}");
            foreach (var reference in pinnedResources)
                IoService.WriteDataLine($"  {reference}");

            // List resources with funded traffic. Only the Etherna Gateway keeps them, a Bee node doesn't.
            if (!gatewayService.IsResourceDownloadFundingSupported)
                return;

            var trafficFundedResources = await gatewayService.GetDownloadFundedResourcesAsync(cancellationToken);
            IoService.WriteDataLine($"Resources with funded traffic: {trafficFundedResources.Length}");
            foreach (var reference in trafficFundedResources)
                IoService.WriteDataLine($"  {reference}");
        }
    }
}
