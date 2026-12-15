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

namespace Etherna.Cli.Commands.Etherna.Chunk
{
    internal sealed class CreateCommandArguments : CommandArgumentsBase
    {
        // Arguments.
        public CommandArgument<string> Source { get; } = new("SOURCE", "File or directory to create the chunks from") { ValueName = "path" };
        public CommandArgument<string> OutputDir { get; } = new("OUTPUT_DIR", "Directory where to save the chunks") { ValueName = "path" };
    }
}
