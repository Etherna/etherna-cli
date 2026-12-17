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
using Etherna.Authentication.Native.CodeFlow;
using Etherna.CliHelper;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Commands;
using Etherna.Cli.Exceptions;
using Etherna.Cli.Extensions;
using Etherna.Cli.Services;
using Etherna.Sdk.Users;
using Etherna.SwarmSdk;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli
{
    internal sealed class Program
    {
        // Consts.
        private const int FailureExitCode = 1;
        private const int InterruptedExitCode = 130; //128 + SIGINT, as the shell reports a process ended by Ctrl+C
        //the log of the run goes on the standard error, leaving the standard output to the data of the commands,
        //and a line of it starts with the time stamp, unless its write refuses it
        private static readonly IoServiceOptions IoServiceOptions = new()
        {
            IsLogOnStandardError = true,
            IsTimeStampAdded = true
        };
        private const int SuccessExitCode = 0;
        private const int TerminatedExitCode = 143; //128 + SIGTERM, as the shell reports a process ended by it
        
        // Methods.
        public static async Task<int> Main(string[] args)
        {
            // The first SIGTERM cancels the run, as the first Ctrl+C does (see RunAsync), and the run it cancels ends
            // with the exit code of a process terminated by it.
            using var cancellation = new CancellationTokenSource();
            var isTerminated = false;
            using var sigTermRegistration = PosixSignalRegistration.Create(
                PosixSignal.SIGTERM,
                context =>
                {
                    context.Cancel = CancelRun(cancellation);
                    isTerminated |= context.Cancel;
                });

            var exitCode = await RunAsync(args, new ConsoleIoService(IoServiceOptions), cancellation);
            return isTerminated && exitCode == InterruptedExitCode ? TerminatedExitCode : exitCode;
        }

        // Internal methods.
        /// <summary>
        /// Register the services of the program, with the Etherna clients configured by the options of the etherna
        /// command, wherever the args give them
        /// </summary>
        /// <param name="services">The services to register to</param>
        /// <param name="ioService">The io service of the run, which the commands and the services write through</param>
        /// <param name="args">The args of the program</param>
        /// <returns>The command line parsed from the args, which the services are configured for</returns>
        /// <exception cref="CommandLineException">The args are not valid. The message is meant for the user</exception>
        internal static ParsedCommandLine ConfigureServices(
            IServiceCollection services,
            IIoService ioService,
            string[] args)
        {
            //services
            services.AddCoreServices();
            var commands = services.AddCliHelper(ioService)
                .AddCommand<EthernaCommand>(subCommands => subCommands
                    .AddCommand<Commands.Etherna.ChunkCommand>(subCommands => subCommands
                        .AddCommand<Commands.Etherna.Chunk.CreateCommand>()
                        .AddCommand<Commands.Etherna.Chunk.UploadCommand>())
                    .AddCommand<Commands.Etherna.DownloadCommand>()
                    .AddCommand<Commands.Etherna.LoginCommand>()
                    .AddCommand<Commands.Etherna.LogoutCommand>()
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
            services.AddSingleton(new JsonResultReporterServiceOptions
            {
                OutputFilePath = ethernaCommandOptions.OutputFilePath.Value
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

            // Keep the session of the login in a file of the user, for the next commands.
            services.Configure<EthernaSignInServiceOptions>(options => options.SessionFilePath = BuildSessionFilePath());

            // Show the url of the browser sign in, to open it by hand when no browser shows it.
            services.Configure<EthernaCodeSignInServiceOptions>(options =>
                options.SignInUrlCallback = url => ioService.WriteLine(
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
        /// <returns>The exit code of the program, the one of an interrupted process when the run is canceled</returns>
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
                var commandLine = ConfigureServices(services, ioService, args);
                await using var serviceProvider = services.BuildServiceProvider();

                // Start etherna command.
                await serviceProvider.GetRequiredService<ICommandManager>().ExecuteAsync(commandLine, cancellation.Token);
                return SuccessExitCode;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                ioService.WriteErrorLine("Canceled.", false);
                return InterruptedExitCode;
            }
            catch (Exception e)
            {
                WriteRunError(ioService, e);
                return FailureExitCode;
            }
            finally
            {
                ioService.CancelKeyPress -= onCancelKeyPress;
            }
#pragma warning restore CA1031
        }

        /// <summary>
        /// Write the error failing the run, unstamped: the message alone of a mistake in the args, of a failed sign in
        /// and of a session over, which are meant for the user, and any other error in full, with its stack trace
        /// </summary>
        /// <param name="ioService">The io service of the run</param>
        /// <param name="exception">The error failing the run</param>
        internal static void WriteRunError(IIoService ioService, Exception exception)
        {
            ArgumentNullException.ThrowIfNull(ioService);
            ArgumentNullException.ThrowIfNull(exception);

            var error = exception switch
            {
                //a mistake in the args, and a failed sign in: their message is meant for the user
                CommandLineException or SignInException => exception.Message,
                //a saved session whose refresh is refused is deleted: the next command signs in again
                _ when exception.FindSessionEnded() is not null =>
                    "The session is over: sign in again, with 'etherna login' to keep the new session",
                _ => exception.ToString()
            };
            ioService.WriteErrorLine(error, false);
        }

        // Helpers.
        /// <summary>
        /// Build the path of the file keeping the session of the login, in the configuration directory of the user
        /// </summary>
        /// <returns>The path, or null when the user has no configuration directory</returns>
        private static string? BuildSessionFilePath()
        {
            //a directory not created yet is created with the session
            var configDirectoryPath = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            //the session of the local dev services is kept apart from the one of the production services
            return configDirectoryPath.Length == 0
                ? null
                : Path.Combine(
                    configDirectoryPath,
                    "etherna-cli",
#if DEVENV
                    "session-devenv.json");
#else
                    "session.json");
#endif
        }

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
