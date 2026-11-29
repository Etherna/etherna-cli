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
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Etherna.GatewayCli.Commands.Etherna.Postage
{
    internal sealed class CreateCommandOptions : CommandOptionsBase
    {
        // Definitions.
        public override IEnumerable<CommandOption> Definitions =>
        [
            new("-a", "--amount", "Specify the amount to use", args => Amount = BzzValue.TryParse(args[0], CultureInfo.InvariantCulture, out var amount) ? amount : throw new ArgumentException($"--amount takes a whole number of PLUR, not '{args[0]}'"), [typeof(long)]),
            new("-d", "--depth", "Specify the postage batch depth", args => Depth = OptionArgParser.ParseInt32("--depth", args[0]), [typeof(int)]), 
            new("-l", "--label", "Set a custom postage batch label", args => Label = args[0], [typeof(string)]),
            new("-t", "--ttl", "Specify the time to live to obtain in days", args => Ttl = TimeSpan.FromDays(OptionArgParser.ParseInt32("--ttl", args[0])), [typeof(int)])
        ];
        public override IEnumerable<OptionRequirementBase> Requirements =>
        [
            new ExclusiveOptionRequirement("--amount", "--ttl"),
            new RequireOneOfOptionRequirement("--amount", "--ttl"),
            new RequireOneOfOptionRequirement("--depth"),
            new MinValueOptionRequirement("--amount", 1),
            new RangeOptionRequirement("--depth", PostageBatch.MinDepth, PostageBatch.MaxDepth),
            new MinValueOptionRequirement("--ttl", 1)
        ];

        // Options.
        public BzzValue? Amount { get; private set; }
        public int Depth { get; private set; }
        public string? Label { get; private set; }
        public TimeSpan? Ttl { get; private set; }
    }
}