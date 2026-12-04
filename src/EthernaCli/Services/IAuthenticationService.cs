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

using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Services
{
    internal interface IAuthenticationService
    {
        /// <summary>
        /// Log in the user, with the api key when it is given, in the browser otherwise, and save the session for
        /// the next commands, in place of the one saved before
        /// </summary>
        /// <param name="cancellationToken">The cancellation token, also stopping the wait for the browser</param>
        Task LogInAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Sign in the user for a command: with the api key when it is given, with the saved session otherwise,
        /// and in the browser when no session is saved
        /// </summary>
        /// <param name="cancellationToken">The cancellation token, also stopping the wait for the browser</param>
        Task SignInAsync(CancellationToken cancellationToken = default);
    }
}