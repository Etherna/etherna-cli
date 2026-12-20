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

using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Commands.Models;
using Etherna.Cli.Extensions;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Etherna.SwarmSdk.Stores;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna.Chunk
{
    [CommandDescription("Upload chunks from a directory", Details = """
        The chunks are the .cac files in CHUNK_DIR, like the ones 'etherna chunk create' saves.
        Without --postage, a new postage batch is bought: deep enough for the chunks, and lasting
        the --ttl days at the current price. Its depth and its price in BZZ are shown first, and
        the purchase waits for a confirmation, unless --auto-purchase is given.
        """)]
    internal sealed class UploadCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService,
        IPostageBatchService postageBatchService,
        TimeProvider timeProvider)
        : CommandBase<UploadCommandArguments, UploadCommandOptions>
    {
        // Consts.
        private const int ChunkBatchMaxSize = 25000;
        private const int UploadMaxRetry = 10;
        private static readonly TimeSpan UploadRetryTimeSpan = TimeSpan.FromSeconds(5);

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            var dirPath = Arguments.ChunkDir.Value!;
            
            // Search chunks.
            var chunkFiles = Directory.GetFiles(dirPath, '*' + LocalDirectoryChunkStore.CacFileExtension, SearchOption.TopDirectoryOnly);
            if (chunkFiles.Length == 0)
                throw new CommandLineException($"No chunks found in \"{dirPath}\"");

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);
            
            // Calculate required postage batch depth.
            using var postageBuckets = new PostageBuckets();
            foreach (var chunkPath in chunkFiles)
            {
                var strHash = Path.GetFileNameWithoutExtension(chunkPath);
                var bucketId = new SwarmHash(strHash).ToBucketId();
                postageBuckets.IncrementCollisions(bucketId);
            }
            var batchDepth = postageBuckets.RequiredPostageBatchDepth;
            
            // Identify postage batch and tag to use.
            var batchId = await postageBatchService.GetUsablePostageBatchAsync(
                batchDepth,
                TimeSpan.FromDays(Options.NewPostageTtlDays.Value),
                Options.NewPostageAutoPurchase.IsFound,
                Options.UsePostageBatchId.IsFound ? Options.UsePostageBatchId.Value : (PostageBatchId?)null,
                Options.NewPostageLabel.Value,
                cancellationToken);
            
            IoService.WriteLine($"Start uploading {chunkFiles.Length} chunks...");
            
            int totalUploaded = 0;
            var uploadStartDateTime = timeProvider.GetUtcNow();
            for (int retry = 0; retry < UploadMaxRetry && totalUploaded < chunkFiles.Length; retry++)
            {
                try
                {
                    var lastUpdateDateTime = timeProvider.GetUtcNow();

                    // Iterate on chunk batches.
                    while(totalUploaded < chunkFiles.Length)
                    {
                        var now = timeProvider.GetUtcNow();
                        if (now - lastUpdateDateTime > TimeSpan.FromSeconds(1))
                        {
                            PrintProgressLine(
                                "Uploading chunks",
                                totalUploaded,
                                chunkFiles.Length,
                                uploadStartDateTime);
                            lastUpdateDateTime = now;
                        }
                        
                        var chunkBatchFiles = chunkFiles.Skip(totalUploaded).Take(ChunkBatchMaxSize).ToArray();
                        
                        var chunkBatch = new List<SwarmChunk>(capacity: chunkBatchFiles.Length);
                        foreach (var chunkFile in chunkBatchFiles)
                            chunkBatch.Add(new SwarmCac(
                                Path.GetFileNameWithoutExtension(chunkFile),
                                await File.ReadAllBytesAsync(chunkFile, cancellationToken)));
                        
                        await gatewayService.ChunksBulkUploadAsync(
                            chunkBatch.ToArray(),
                            batchId,
                            cancellationToken: cancellationToken);
                        retry = 0;

                        totalUploaded += chunkBatchFiles.Length;
                    }
                }
                catch (Exception e) when (
                    (e is HttpRequestException
                        or InvalidOperationException
                        or WebSocketException
                        or OperationCanceledException
                        or TimeoutException) &&
                    //neither a canceled run nor a session over can succeed retrying
                    !cancellationToken.IsCancellationRequested &&
                    e.FindSessionEnded() is null)
                {
                    IoService.WriteErrorLine("Error uploading chunks");
                    IoService.WriteException(e);

                    if (retry + 1 < UploadMaxRetry)
                    {
                        IoService.WriteLine("Retry...");
                        await Task.Delay(UploadRetryTimeSpan, timeProvider, cancellationToken);
                    }
                }
            }
            
            if (totalUploaded < chunkFiles.Length)
                throw new InvalidOperationException(
                    $"Can't upload the chunks after {UploadMaxRetry} retries: {totalUploaded} of {chunkFiles.Length} uploaded");
            
            PrintProgressLine(
                "Uploading chunks",
                totalUploaded,
                chunkFiles.Length,
                uploadStartDateTime);
            IoService.WriteSuccessLine($"Uploaded {totalUploaded} chunks successfully.");
        }

        // Helpers.
        private void PrintProgressLine(string message, long uploadedChunks, long totalChunks, DateTimeOffset startDateTime)
        {
            // Calculate ETA.
            var elapsedTime = timeProvider.GetUtcNow() - startDateTime;
            TimeSpan? eta = null;
            var progressStatus = (double)uploadedChunks / totalChunks;
            if (progressStatus != 0)
            {
                var totalRequiredTime = TimeSpan.FromSeconds(elapsedTime.TotalSeconds / progressStatus);
                eta = totalRequiredTime - elapsedTime;
            }

            // Print update.
            var strBuilder = new StringBuilder();

            strBuilder.Append(CultureInfo.InvariantCulture,
                $"{message} ({(progressStatus * 100):N2}%) {uploadedChunks} chunks of {totalChunks}.");

            if (eta is not null)
                strBuilder.Append(CultureInfo.InvariantCulture, $" ETA: {eta:hh\\:mm\\:ss}");

            IoService.WriteProgress(strBuilder.ToString(), false);
        }
    }
}