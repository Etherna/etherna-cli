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

using Etherna.Authentication.Native.CodeFlow;
using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Commands;
using Etherna.Cli.Services;
using Etherna.Sdk.Users;
using Etherna.SwarmSdk;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli
{
    internal sealed class Program
    {
        // Consts.
        private const int FailureExitCode = 1;
        //the output is the log of the run: a line starts with the time stamp, unless its write refuses it
        private static readonly IoServiceOptions IoServiceOptions = new() { IsTimeStampAdded = true };
        private const int SuccessExitCode = 0;
        
        // Methods.
        public static async Task<int> Main(string[] args)
        {
            // The first SIGTERM cancels the run, as the first Ctrl+C does: see RunAsync.
            using var cancellation = new CancellationTokenSource();
            using var sigTermRegistration = PosixSignalRegistration.Create(
                PosixSignal.SIGTERM,
                context => context.Cancel = CancelRun(cancellation));

            return await RunAsync(args, new ConsoleIoService(IoServiceOptions), cancellation);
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
            var commands = services.AddCliHelper<ConsoleIoService>(ioServiceOptions: IoServiceOptions)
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
            //the scopes asked at sign in are the ones of the registered clients
            var ethernaClientsBuilder = services.AddEthernaUserClients(
                CommonConsts.EthernaCliClientId,
                null,
                11430,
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

            // Show the url of the browser sign in, to open it by hand when no browser shows it.
            services.AddOptions<EthernaCodeSignInServiceOptions>()
                .Configure<IIoService>((options, ioService) => options.SignInUrlCallback = url => ioService.WriteLine(
                    $"""
                     Opening the browser to sign in. If it doesn't open, sign in at:
                       {url}
                     """));

            return commandLine;
        }

        /// <summary>
        /// Run the program: configure its services from the args, and execute the command line they give. The first
        /// cancel key pressed cancels the run, so the command stops cleanly, and a second one ends the process at
        /// once, as it would without this handler
        /// </summary>
        /// <param name="args">The args of the program</param>
        /// <param name="ioService">The io service of the run, which the commands and the services write through,
        /// and the errors are reported on</param>
        /// <param name="cancellation">Cancels the run, handing its token to every command</param>
        /// <returns>The exit code of the program</returns>
        internal static async Task<int> RunAsync(
            string[] args,
            IIoService ioService,
            CancellationTokenSource cancellation)
        {
            ArgumentNullException.ThrowIfNull(ioService);
            ArgumentNullException.ThrowIfNull(cancellation);

            ConsoleCancelEventHandler onCancelKeyPress = (_, e) => e.Cancel = CancelRun(cancellation);
            ioService.CancelKeyPress += onCancelKeyPress;

#pragma warning disable CA1031
            try
            {
                var services = new ServiceCollection();
                var commandLine = ConfigureServices(services, args);
                //one io service for the whole run: an error ends the progress line a command left open
                services.Replace(ServiceDescriptor.Singleton(ioService));
                await using var serviceProvider = services.BuildServiceProvider();

                // Start etherna command.
                await serviceProvider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine, cancellation.Token);
                return SuccessExitCode;
            }
            catch (ArgumentException e)
            {
                //a mistake in the args: its message is meant for the user
                ioService.WriteErrorLine(e.Message, false);
                return FailureExitCode;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                ioService.WriteErrorLine("Canceled", false);
                return FailureExitCode;
            }
            catch (Exception e)
            {
                ioService.WriteErrorLine(e.ToString(), false);
                return FailureExitCode;
            }
            finally
            {
                ioService.CancelKeyPress -= onCancelKeyPress;
            }
#pragma warning restore CA1031
        }

        // Helpers.
        /// <summary>
        /// Cancel the run at the first request to stop it, by the cancel key or by a signal, and leave a second one
        /// to end the process
        /// </summary>
        /// <param name="cancellation">Cancels the run</param>
        /// <returns>Whether the process keeps running, to end the run canceled</returns>
        private static bool CancelRun(CancellationTokenSource cancellation)
        {
            if (cancellation.IsCancellationRequested)
                return false;

            cancellation.Cancel();
            return true;
        }
    }
}
