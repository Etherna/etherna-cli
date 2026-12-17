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

using Etherna.Authentication.Native;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Commands.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna
{
    [CommandDescription("Log out, ending the session kept by login", PrintHelpWithNoArgs = false)]
    internal sealed class LogoutCommand(
        IEthernaSignInService ethernaSignInService)
        : CommandBase
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new CommandLineException("Logout doesn't receive arguments");

            // End the saved session, deleting it and revoking it on the SSO.
            if (!await ethernaSignInService.TryRestoreSessionAsync(cancellationToken))
            {
                IoService.WriteLine("No session to log out");
                return;
            }

            if (await ethernaSignInService.SignOutAsync(cancellationToken))
                IoService.WriteSuccessLine("Logged out");
            else
                //the session is deleted here, and no one holds its tokens anymore
                IoService.WriteSuccessLine("Logged out, but the SSO couldn't revoke the session: it ends when it expires");
        }
    }
}
