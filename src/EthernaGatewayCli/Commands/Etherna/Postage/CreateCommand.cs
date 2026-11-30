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

using Etherna.CliHelper.Commands.Models;
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using System;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna.Postage
{
    internal sealed class CreateCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService)
        : CommandBase
    {
        // Properties.
        public override string Description => "Create a new postage batch";
        public override CreateCommandOptions Options { get; } = new();
        
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 0)
                throw new ArgumentException("Create postage batch doesn't receive arguments");
            
            // Authenticate user.
            await authService.SignInAsync();
            
            // Create postage.
            BzzValue amount;
            if (Options.AmountPlur.IsFound) amount = BzzValue.FromPlurDecimal(Options.AmountPlur.Value);
            else if (Options.TtlDays.IsFound)
            {
                var chainState = await gatewayService.GetChainStateAsync();
                amount = PostageBatch.CalculateAmount(chainState.CurrentPrice, TimeSpan.FromDays(Options.TtlDays.Value));
            }
            else throw new InvalidOperationException("Amount or TTL are required");
            
            var (batchId, _) = await gatewayService.BuyPostageBatchAsync(
                amount,
                Options.Depth.Value,
                Options.Label.Value,
                onWaitingBatchCreation: () => IoService.Write("Waiting for batch created... (it may take a while)"),
                onBatchCreated: _ => IoService.WriteLine(". Done"),
                onWaitingBatchUsable: () => IoService.Write("Waiting for batch being usable... (it may take a while)"),
                onBatchUsable: () => IoService.WriteLine(". Done"));
            
            // Print result.
            IoService.WriteLine();
            IoService.WriteLine($"Postage batch id: {batchId}");
        }
    }
}