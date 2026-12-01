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
using Etherna.CliHelper.Commands.Models.OptionRequirements;
using System;
using System.Collections.Generic;

namespace Etherna.GatewayCli.Commands
{
    internal sealed class EthernaCommandOptions : CommandOptionsBase
    {
        // Options.
        public CommandOption<string> ApiKey { get; } = new("-k", "--api-key", "Api Key (optional)");
        public CommandOption<string> ApiKeyFilePath { get; } = new(null, "--api-key-file", "Read the Api Key from a file");
        public CommandOption UseBeeApi { get; } = new(null, "--bee", "Use bee API");
        public CommandOption IsDryRun { get; } = new(null, "--dry", "Run in dry mode. Any action on swarm gateway is performed read-only");
        public CommandConvertedOption<string> CustomGatewayUrl { get; } = new(null, "--gateway-url", "Custom gateway url", ConvertGatewayUrl);
        public CommandOption IgnoreUpdate { get; } = new("-i", "--ignore-update", "Ignore new versions of EthernaGatewayCli");

        // Requirements.
        public override IEnumerable<OptionRequirementBase> Requirements =>
        [
            new ExclusiveOptionRequirement(ApiKey, ApiKeyFilePath)
        ];

        // Helpers.
        private static string ConvertGatewayUrl(string value) =>
            Uri.TryCreate(value, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
                ? value
                : throw new ArgumentException($"'{value}' is not an absolute http or https url for --gateway-url.");
    }
}
