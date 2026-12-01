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
using System;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands
{
    internal sealed class EthernaCommand(
        IAppVersionService appVersionService,
        EthernaCommandOptions startupOptions)
        : CommandBase
    {
        // Properties.
        public override string Description => 
            """
            A CLI interface to the Etherna Gateway.
            
                Program distributed under AGPLv3 license. Copyright since 2024 by Etherna SA.
                You can find source code at: https://github.com/Etherna/etherna-gateway-cli
            """;
        public override bool IsRootCommand => true;
        public override EthernaCommandOptions Options { get; } = new();
        
        // Protected methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);
            
            // Services are configured with the options preceding the first command.
            if (Options.ApiKey.Value != startupOptions.ApiKey.Value ||
                Options.ApiKeyFilePath.Value != startupOptions.ApiKeyFilePath.Value ||
                Options.CustomGatewayUrl.Value != startupOptions.CustomGatewayUrl.Value ||
                Options.IsDryRun.IsFound != startupOptions.IsDryRun.IsFound ||
                Options.UseBeeApi.IsFound != startupOptions.UseBeeApi.IsFound)
                throw new ArgumentException(
                    "--api-key, --api-key-file, --bee, --dry and --gateway-url are accepted only before the first command");
            
            // Check for new versions.
            var newVersionAvailable = await appVersionService.CheckNewVersionAsync();
            if (newVersionAvailable && !Options.IgnoreUpdate.IsFound)
                return;

            if (Options.IsDryRun.IsFound)
                IoService.WriteLine("Dry Run");
            
            await ExecuteSubCommandAsync(commandArgs);
        }
    }
}