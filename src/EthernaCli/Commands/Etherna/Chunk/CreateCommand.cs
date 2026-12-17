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
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Services;
using Etherna.SwarmSdk.Hashing;
using Etherna.SwarmSdk.Services;
using Etherna.SwarmSdk.Stores;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Chunk
{
    [CommandDescription("Create swarm chunks from a file or directory, and save locally")]
    internal sealed class CreateCommand(
        IChunkService chunkService,
        IFileService fileService,
        IResultReporterService resultReporterService)
        : CommandBase<CreateCommandArguments, CreateCommandOptions>
    {
        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var sourcePath = Arguments.Source.Value!;
            var outputDirPath = Arguments.OutputDir.Value!;

            // Start the report of the results, before anything can fail.
            await resultReporterService.StartReportAsync();
            
            // Create chunks.
            UploadEvaluationResult result;
            try
            {
                if (File.Exists(sourcePath)) //is a file
                {
                    var fileName = Path.GetFileName(sourcePath);
                    var mimeType = fileService.GetMimeType(sourcePath);
                    await using var stream = File.OpenRead(sourcePath);
                    result = await chunkService.UploadSingleFileAsync(
                        stream,
                        mimeType,
                        fileName,
                        new Hasher(),
                        chunkStore: new LocalDirectoryChunkStore(outputDirPath, true),
                        cancellationToken: cancellationToken);
                }
                else if (Directory.Exists(sourcePath)) //is a directory
                {
                    result = await chunkService.UploadDirectoryAsync(
                        sourcePath,
                        new Hasher(),
                        indexFilename: Options.IndexFilename.Value,
                        errorFilename: null,
                        chunkStore: new LocalDirectoryChunkStore(outputDirPath, true),
                        cancellationToken: cancellationToken);
                }
                else
                {
                    throw new FileNotFoundException("Source path does not exist");
                }
            }
            //a canceled run reports no result of what it interrupted
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                await resultReporterService.ReportResultAsync(CommandResult.Failed(e, sourcePath));
                throw;
            }
                
            IoService.WriteLine($"Created {result.PostageStampIssuer.Buckets.TotalChunks} chunks");
            IoService.WriteLine($"Root reference: {result.Reference}");
            await resultReporterService.ReportResultAsync(CommandResult.ChunksCreated(sourcePath, result.Reference));
        }
    }
}