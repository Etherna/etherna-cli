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
using Etherna.CliHelper.Commands.Models.OptionRequirements;
using Etherna.SwarmSdk.Models;
using System.Collections.Generic;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    internal sealed class CreateCommandOptions : CommandOptionsBase
    {
        // Options.
        public CommandOption<long> AmountPlur { get; } = new("-a", "--amount", "Specify the amount to use") { ArgNames = ["plur"] };
        public CommandOption<int> Depth { get; } = new("-d", "--depth", "Specify the postage batch depth") { ArgNames = ["number"] };
        public CommandOption<string> Label { get; } = new("-l", "--label", "Set a custom postage batch label") { ArgNames = ["text"] };
        public CommandOption<int> TtlDays { get; } = new("-t", "--ttl", "Specify the time to live to obtain in days") { ArgNames = ["days"] };

        // Requirements.
        public override IEnumerable<OptionRequirementBase> Requirements =>
        [
            new ExclusiveOptionRequirement(AmountPlur, TtlDays),
            new RequireOneOfOptionRequirement(AmountPlur, TtlDays),
            new RequireOneOfOptionRequirement(Depth),
            new MinValueOptionRequirement<long>(AmountPlur, 1),
            new RangeOptionRequirement<int>(Depth, PostageBatch.MinDepth, PostageBatch.MaxDepth),
            new MinValueOptionRequirement<int>(TtlDays, CommonConsts.MinPostageBatchTtlDays)
        ];
    }
}
