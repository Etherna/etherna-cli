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
using Etherna.SwarmSdk.Models;
using System.Collections.Generic;

namespace Etherna.GatewayCli.Commands.Etherna
{
    internal sealed class UploadCommandOptions : CommandOptionsBase
    {
        // Consts.
        private const int DefaultPostageBatchTtlDays = 365;

        // Options.
        public CommandOption<PostageBatchId> UsePostageBatchId { get; } = new(null, "--postage", "Use an existing postage batch. Create a new otherwise");
        public CommandOption NewPostageAutoPurchase { get; } = new("-A", "--auto-purchase", "Auto purchase new postage batch");
        public CommandOption<ushort> CompactLevel { get; } = new("-c", "--compact-level", "Chunks compact level");
        public CommandEnumOption<RedundancyLevel> RedundancyLevel { get; } = new("-r", "--redundancy-level", "Redundancy level: 0=None, 1=Medium, 2=Strong, 3=Insane, 4=Paranoid");
        public CommandOption<string> NewPostageLabel { get; } = new("-l", "--label", "Label of new postage batch");
        public CommandOption<int> NewPostageTtlDays { get; } = new("-t", "--ttl", $"TTL (days) of new postage batch (default: {DefaultPostageBatchTtlDays} days)", DefaultPostageBatchTtlDays);
        public CommandOption OfferDownload { get; } = new("-f", "--fund-traffic", "Fund resource traffic to everyone");
        public CommandOption NoPin { get; } = new(null, "--no-pin", "Don't pin resource (pinning enabled by default)");

        // Requirements.
        public override IEnumerable<OptionRequirementBase> Requirements =>
        [
            new IfPresentThenOptionRequirement(UsePostageBatchId, new ForbiddenOptionRequirement(NewPostageAutoPurchase, NewPostageLabel, NewPostageTtlDays)),
            new MinValueOptionRequirement<int>(NewPostageTtlDays, 1)
        ];
    }
}
