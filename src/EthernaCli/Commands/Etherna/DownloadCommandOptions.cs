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
using System;

namespace Etherna.Cli.Commands.Etherna
{
    internal sealed class DownloadCommandOptions : CommandOptionsBase
    {
        // Options.
        public CommandOption RunAnonymously { get; } = new("-a", "--anon", "Download resource anonymously");
        public CommandOption<string> OutputPath { get; } = new("-o", "--output", "Resource output path. Default: current directory", Environment.CurrentDirectory) { ArgNames = ["path"] };
    }
}
