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
using Etherna.CliHelper.Services;
using Etherna.GatewayCli.Commands;
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users;
using Etherna.SwarmSdk;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace Etherna.GatewayCli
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
            /****
             * WORKAROUND
             * Arguments are parsed twice: once here upfront, and again with full validation inside
             * EthernaCommand.RunAsync. This is still required because some service registrations
             * need parsed root options (the api key, or its file, handed to the authentication
             * service, the gateway client compatibility, dry mode and url).
             * To be removed when options parsed by commands become accessible from DI (CliHelper
             * evolution), and the gateway client registration can read its settings lazily (SDK).
             */
            var ethernaCommandOptions = new EthernaCommandOptions();
            try
            {
                ethernaCommandOptions.ParseArgs(args, new SilentIoService());
            }
            catch (ArgumentException)
            {
                //something else than a root option at the start of the args, like a help request, or a
                //mistake: RunAsync parses the args again, and reports the real mistakes
            }
            /* END WORKAROUND
             ****/

            // Setup DI.
            var services = new ServiceCollection();

            //services
            services.AddCoreServices();
            services.AddSingleton(new AuthenticationServiceOptions
            {
                ApiKey = ethernaCommandOptions.ApiKey.Value,
                ApiKeyFilePath = ethernaCommandOptions.ApiKeyFilePath.Value
            });
            services.AddSingleton(ethernaCommandOptions);
            services.AddCliHelper<ConsoleIoService>()
                .AddCommand<Commands.EthernaCommand>(subCommands => subCommands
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
            
            // Register etherna service clients.
            var ethernaClientsBuilder = services.AddEthernaUserClients(
                CommonConsts.EthernaGatewayCliClientId,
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

            var serviceProvider = services.BuildServiceProvider();
            
            // Start etherna command.
            var ethernaCommand = serviceProvider.GetRequiredService<EthernaCommand>();
            var ioService = serviceProvider.GetRequiredService<IIoService>();

#pragma warning disable CA1031
            try
            {
                await ethernaCommand.RunAsync(args);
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
    }
}
