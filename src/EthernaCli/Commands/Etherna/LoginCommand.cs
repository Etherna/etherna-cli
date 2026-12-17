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
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna
{
    [CommandDescription("Log in, keeping the session for the next commands", PrintHelpWithNoArgs = false, Details = """
        The session is saved readable by the user only, in etherna-cli/session.json under the
        configuration directory of the user (~/.config on Linux and macOS, %APPDATA% on Windows),
        in place of the one saved before. The next commands use it without signing in, until it
        expires or 'etherna logout' ends it. With --api-key or --api-key-file the login uses the
        api key instead of the browser, and a command given an api key uses it in place of the
        saved session.
        """)]
    internal sealed class LoginCommand(
        IAuthenticationService authService)
        : CommandBase
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new CommandLineException("Login doesn't receive arguments");

            // Log in.
            await authService.LogInAsync(cancellationToken);
            IoService.WriteSuccessLine("Logged in: the next commands use this session");
        }
    }
}
