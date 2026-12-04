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
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands
{
    [CommandDescription("A CLI interface to Etherna services", Details = """
        Program distributed under AGPLv3 license. Copyright since 2024 by Etherna SA.
        You can find source code at: https://github.com/Etherna/etherna-cli
        """)]
    internal sealed class EthernaCommand(
        IAppVersionService appVersionService)
        : CommandWithOptionsBase<EthernaCommandOptions>
    {
        // Protected methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            IoService.WriteLine($"Etherna CLI (v{appVersionService.CurrentVersion})", false);
            IoService.WriteLine();

            // Check for new versions, unless they are ignored.
            if (!Options.IgnoreUpdate.IsFound &&
                await appVersionService.CheckNewVersionAsync(cancellationToken))
                return;

            if (Options.IsDryRun.IsFound)
                IoService.WriteLine("Dry Run", false);
            
            await ExecuteSubCommandAsync(commandArgs, cancellationToken);
        }
    }
}