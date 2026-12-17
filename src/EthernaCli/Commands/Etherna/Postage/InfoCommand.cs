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

using Etherna.CliHelper.Commands.Models;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Exceptions;
using Etherna.SwarmSdk.JsonConverters;
using Etherna.SwarmSdk.Models;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    [CommandDescription("Get info about a postage batch")]
    internal sealed class InfoCommand(
        IGatewayService gatewayService)
        : CommandWithArgumentsBase<InfoCommandArguments>
    {
        // Consts.
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            Converters =
            {
                new BzzValueJsonConverter(NumericFormat.AsString),
                new PostageBatchIdJsonConverter(),
                new XDaiValueJsonConverter(NumericFormat.AsString)
            },
            TypeInfoResolver = PostageBatchJsonSerializerContext.Default,
            WriteIndented = true
        };

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Get postage info.
            //the gateway gives it to anyone: no user is signed in
            PostageBatchResponse? postageBatchResponse = null;
            try
            {
                postageBatchResponse = await gatewayService.GetPostageBatchAsync(Arguments.PostageId.Value, cancellationToken: cancellationToken);
            }
            catch (SwarmSdkApiException e) when (e.StatusCode == 404)
            { }

            // Print result.
            if (postageBatchResponse is null)
            {
                IoService.WriteLine("Postage batch not found.");
                return;
            }

            IoService.WriteDataLine(JsonSerializer.Serialize(
                postageBatchResponse.PostageBatch,
                SerializerOptions.GetTypeInfo(typeof(PostageBatch))));
            if (postageBatchResponse.Error is not null)
                IoService.WriteErrorLine(
                    $"Postage batch not read live, BlockNumber, Exists and Ttl are unknown: {postageBatchResponse.Error}");
        }
    }
}