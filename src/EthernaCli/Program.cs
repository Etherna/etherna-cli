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

using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Commands;
using Etherna.Cli.Services;
using Etherna.Sdk.Users;
using Etherna.SwarmSdk;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace Etherna.Cli
{
    internal sealed class Program
    {
        // Consts.
        private static readonly string[] ApiScopes = ["userApi.gateway"];
        private const int FailureExitCode = 1;
        private const int SuccessExitCode = 0;
        
        // Methods.
        public static async Task<int> Main(string[] args)
        {
            var ioService = new ConsoleIoService();

#pragma warning disable CA1031
            try
            {
                var services = new ServiceCollection();
                var commandLine = ConfigureServices(services, args);
                await using var serviceProvider = services.BuildServiceProvider();

                // Start etherna command.
                await serviceProvider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine);
                return SuccessExitCode;
            }
            catch (ArgumentException e)
            {
                //a mistake in the args: its message is meant for the user
                ioService.WriteErrorLine(e.Message);
                return FailureExitCode;
            }
            catch (Exception e)
            {
                ioService.WriteLine();
                ioService.WriteLine(e.ToString());
                return FailureExitCode;
            }
#pragma warning restore CA1031
        }

        // Internal methods.
        /// <summary>
        /// Register the services of the program, with the Etherna clients configured by the options of the etherna
        /// command, wherever the args give them
        /// </summary>
        /// <param name="services">The services to register to</param>
        /// <param name="args">The args of the program</param>
        /// <returns>The command line parsed from the args, which the services are configured for</returns>
        /// <exception cref="ArgumentException">The args are not valid. The message is meant for the user</exception>
        internal static ParsedCommandLine ConfigureServices(IServiceCollection services, string[] args)
        {
            //services
            services.AddCoreServices();
            var commands = services.AddCliHelper<ConsoleIoService>()
                .AddCommand<EthernaCommand>(subCommands => subCommands
                    .AddCommand<Commands.Etherna.ChunkCommand>(subCommands => subCommands
                        .AddCommand<Commands.Etherna.Chunk.CreateCommand>()
                        .AddCommand<Commands.Etherna.Chunk.UploadCommand>())
                    .AddCommand<Commands.Etherna.DownloadCommand>()
                    .AddCommand<Commands.Etherna.PostageCommand>(subCommands => subCommands
                        .AddCommand<Commands.Etherna.Postage.CreateCommand>()
                        .AddCommand<Commands.Etherna.Postage.InfoCommand>())
                    .AddCommand<Commands.Etherna.ResourceCommand>(subCommands => subCommands
                        .AddCommand<Commands.Etherna.Resource.DefundCommand>()
                        .AddCommand<Commands.Etherna.Resource.FundCommand>()
                        .AddCommand<Commands.Etherna.Resource.ListCommand>()
                        .AddCommand<Commands.Etherna.Resource.PinCommand>()
                        .AddCommand<Commands.Etherna.Resource.UnpinCommand>())
                    .AddCommand<Commands.Etherna.UploadCommand>());

            // Parse the args, before the services they configure are built.
            var commandLine = commands.Parse<EthernaCommand>(args);
            var ethernaCommandOptions = commandLine.GetOptions<EthernaCommandOptions>();

            services.AddSingleton(new AuthenticationServiceOptions
            {
                ApiKey = ethernaCommandOptions.ApiKey.Value,
                ApiKeyFilePath = ethernaCommandOptions.ApiKeyFilePath.Value
            });

            // Register etherna service clients.
            var ethernaClientsBuilder = services.AddEthernaUserClients(
                CommonConsts.EthernaCliClientId,
                null,
                11430,
                ApiScopes,
#if DEVENV
                authority: "https://localhost:44379/",
#else
                authority: EthernaUserClientsBuilder.DefaultSsoUrl,
#endif
                httpClientName: CommonConsts.HttpClientName,
                configureHttpClient: c =>
                {
                    c.Timeout = TimeSpan.FromMinutes(30);
                });
            ethernaClientsBuilder.AddEthernaGatewayClient(
                apiCompatibility: ethernaCommandOptions.UseBeeApi.IsFound ? SwarmClients.Bee : SwarmClients.Beehive,
                dryMode: ethernaCommandOptions.IsDryRun.IsFound,
#if DEVENV
                gatewayBaseUrl: ethernaCommandOptions.CustomGatewayUrl.Value ?? "http://localhost:1633/"
#else
                gatewayBaseUrl: ethernaCommandOptions.CustomGatewayUrl.Value ?? EthernaUserClientsBuilder.DefaultGatewayUrl
#endif
                );

            return commandLine;
        }
    }
}
