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

using Etherna.Cli.Models.Domain;
using System.Threading.Tasks;

namespace Etherna.Cli.Services
{
    /// <summary>
    /// Reports the results of a command, each one as soon as it completes, so a run that ends early leaves the
    /// results of what it did. A report takes no cancellation: the result of what is done, and maybe paid, is
    /// written also when the run is canceled meanwhile.
    /// </summary>
    internal interface IResultReporterService
    {
        /// <summary>
        /// Report a result of the command.
        /// </summary>
        /// <param name="result">The result</param>
        Task ReportResultAsync(CommandResult result);

        /// <summary>
        /// Start the report of a run, before its first result: the output is left with the results of this run
        /// alone.
        /// </summary>
        Task StartReportAsync();
    }
}
