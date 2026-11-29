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

using Etherna.CliHelper;
using Etherna.CliHelper.Commands.Models;
using Etherna.CliHelper.Services;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Etherna.GatewayCli
{
    /// <summary>
    /// Builds a command as CliHelper does, from a container holding the services it asks for
    /// </summary>
    internal static class CommandFactory
    {
        public static TCommand Create<TCommand>(
            IIoService ioService,
            Action<IServiceCollection>? configureServices = null)
            where TCommand : CommandBase
        {
            var services = new ServiceCollection();
            configureServices?.Invoke(services);
            services.AddCliHelper<ConsoleIoService>()
                .AddCommand<TCommand>();
            services.AddSingleton(ioService); //replaces the console io service

            return services.BuildServiceProvider().GetRequiredService<TCommand>();
        }
    }
}
