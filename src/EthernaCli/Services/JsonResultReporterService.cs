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

using Etherna.CliHelper.Services;
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Models.ResultDtos;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace Etherna.Cli.Services
{
    /// <summary>
    /// Writes the results as JSON Lines, a line for each result, as soon as it is reported: appended to the file
    /// of the results, which is closed after each line, or written on the standard output as data of the program,
    /// apart from the log. It is how the Etherna Video Importer writes its results.
    /// </summary>
    internal sealed class JsonResultReporterService(
        IIoService ioService,
        JsonResultReporterServiceOptions options,
        TimeProvider timeProvider)
        : IResultReporterService
    {
        // Methods.
        public Task ReportResultAsync(CommandResult result)
        {
            ArgumentNullException.ThrowIfNull(result);

            if (options.OutputFilePath is null)
                return Task.CompletedTask;

            var line = JsonSerializer.Serialize(
                new CommandResultDto(result, timeProvider.GetUtcNow().UtcDateTime),
                CommandResultJsonSerializerContext.Default.CommandResultDto);

            if (options.OutputFilePath == JsonResultReporterServiceOptions.StandardOutputPath)
            {
                ioService.WriteDataLine(line);
                return Task.CompletedTask;
            }

            return File.AppendAllTextAsync(options.OutputFilePath, line + "\n");
        }

        /// <summary>
        /// Create the file of the results, or empty it: it keeps the results of this run alone, also when the
        /// run ends before its first result
        /// </summary>
        public Task StartReportAsync() =>
            options.OutputFilePath is null or JsonResultReporterServiceOptions.StandardOutputPath
                ? Task.CompletedTask
                : File.WriteAllTextAsync(options.OutputFilePath, "");
    }
}
