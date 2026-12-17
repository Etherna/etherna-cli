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
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    [CommandDescription("Create a new postage batch", Details = """
        The amount is the PLUR (1 BZZ is 10^16 PLUR) paid for each chunk of the batch, and --ttl
        calculates it from the current price, for the batch to last the days given. A batch of
        depth D is paid for 2^D chunks, so it costs the amount times 2^D.
        """)]
    internal sealed class CreateCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService,
        IResultReporterService resultReporterService)
        : CommandWithOptionsBase<CreateCommandOptions>
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new CommandLineException("Create postage batch doesn't receive arguments");

            // Start the report of the results, before anything can fail.
            await resultReporterService.StartReportAsync();
            
            // Authenticate user.
            await authService.SignInAsync(cancellationToken);
            
            // Create postage.
            PostageBatchId? batchId = null;
            try
            {
                BzzValue amount;
                if (Options.AmountPlur.IsFound) amount = BzzValue.FromPlurDecimal(Options.AmountPlur.Value);
                else if (Options.TtlDays.IsFound)
                {
                    var chainState = await gatewayService.GetChainStateAsync(cancellationToken: cancellationToken);
                    amount = PostageBatch.CalculateAmount(chainState.CurrentPrice, TimeSpan.FromDays(Options.TtlDays.Value));
                }
                else throw new InvalidOperationException("Amount or TTL are required");

                (batchId, _) = await gatewayService.BuyPostageBatchAsync(
                    amount,
                    Options.Depth.Value,
                    Options.Label.Value,
                    onWaitingBatchCreation: () => IoService.Write("Waiting for batch created... (it may take a while)"),
                    onBatchCreated: id =>
                    {
                        batchId = id;
                        IoService.WriteLine(". Done");
                    },
                    onWaitingBatchUsable: () => IoService.Write("Waiting for batch being usable... (it may take a while)"),
                    onBatchUsable: () => IoService.WriteLine(". Done"),
                    cancellationToken: cancellationToken);
            }
            //a canceled run reports no result of what it interrupted
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                //with its id, when it is a batch already bought that failed to become usable
                await resultReporterService.ReportResultAsync(CommandResult.Failed(e, postageBatchId: batchId));
                throw;
            }
            
            // Print result.
            IoService.WriteLine();
            IoService.WriteLine($"Postage batch id: {batchId}");
            await resultReporterService.ReportResultAsync(CommandResult.PostageBatchCreated(batchId.Value));
        }
    }
}