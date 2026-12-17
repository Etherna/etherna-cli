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

namespace Etherna.Cli.Services
{
    internal sealed class JsonResultReporterServiceOptions
    {
        // Consts.
        /// <summary>
        /// The output path writing the results on the standard output, as a dash does for the POSIX utilities
        /// </summary>
        public const string StandardOutputPath = "-";

        // Properties.
        /// <summary>
        /// The file of the results, <see cref="StandardOutputPath"/> for the standard output, null for no results
        /// </summary>
        public string? OutputFilePath { get; init; }
    }
}
