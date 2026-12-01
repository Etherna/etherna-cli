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
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna
{
    internal sealed class UploadCommand(
        IAuthenticationService authService,
        IFileService fileService,
        IGatewayService gatewayService,
        IPostageBatchService postageBatchService,
        TimeProvider timeProvider)
        : CommandBase
    {
        // Consts.
        private const int UploadMaxRetry = 10;
        private readonly TimeSpan UploadRetryTimeSpan = TimeSpan.FromSeconds(5);

        // Properties.
        public override UploadCommandArguments Arguments { get; } = new();
        public override string Description => "Upload files and directories to Swarm";
        public override UploadCommandOptions Options { get; } = new();

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            string[] paths = [.. Arguments.Sources.Values];

            // Authenticate user.
            await authService.SignInAsync();
            
            // Search files and calculate required postage batch depth.
            var batchDepth = await postageBatchService.CalculatePostageBatchDepthAsync(
                paths,
                Options.CompactLevel.Value,
                Options.RedundancyLevel.Value);
            
            // Identify postage batch to use.
            var postageBatchId = await postageBatchService.GetUsablePostageBatchAsync(
                batchDepth,
                TimeSpan.FromDays(Options.NewPostageTtlDays.Value),
                Options.NewPostageAutoPurchase.IsFound,
                Options.UsePostageBatchId.IsFound ? Options.UsePostageBatchId.Value : (PostageBatchId?)null,
                Options.NewPostageLabel.Value);

            // Upload file.
            foreach (var path in paths)
            {
                IoService.WriteLine($"Uploading {path}...");
                
                var uploadSucceeded = false;
                SwarmReference reference = default!;
                for (int i = 0; i < UploadMaxRetry && !uploadSucceeded; i++)
                {
                    try
                    {
                        if(File.Exists(path)) //is a file
                        {
                            await using var fileStream = File.OpenRead(path);
                            var mimeType = fileService.GetMimeType(path);
                        
                            reference = await gatewayService.UploadFileAsync(
                                fileStream,
                                postageBatchId,
                                compactLevel: Options.CompactLevel.Value,
                                name: Path.GetFileName(path),
                                contentType: mimeType,
                                redundancyLevel: Options.RedundancyLevel.Value,
                                pin: Options.Pin.IsFound);
                        }
                        else if (Directory.Exists(path)) //is a directory
                        {
                            reference = await gatewayService.UploadDirectoryAsync(
                                path,
                                postageBatchId,
                                compactLevel: Options.CompactLevel.Value,
                                redundancyLevel: Options.RedundancyLevel.Value,
                                pin: Options.Pin.IsFound);
                        }
                        else //invalid path
                            throw new InvalidOperationException($"Path {path} is not valid");
                        
                        IoService.WriteLine($"Reference: {reference}");
                        
                        uploadSucceeded = true;
                    }
#pragma warning disable CA1031
                    catch (Exception e)
                    {
                        IoService.WriteErrorLine($"Error uploading {path}");
                        IoService.WriteLine(e.ToString());
                        
                        if (i + 1 < UploadMaxRetry)
                        {
                            IoService.WriteLine("Retry...");
                            await Task.Delay(UploadRetryTimeSpan, timeProvider);
                        }
                    }
#pragma warning restore CA1031
                }

                if (!uploadSucceeded)
                    throw new InvalidOperationException($"Can't upload \"{path}\" after {UploadMaxRetry} retries");

                if (Options.OfferDownload.IsFound)
                {
#pragma warning disable CA1031
                    try
                    {
                        await gatewayService.FundResourceDownloadAsync(reference.Hash);
                        IoService.WriteLine($"Resource traffic funded");
                    }
                    catch (Exception e)
                    {
                        IoService.WriteErrorLine($"Error funding resource traffic");
                        IoService.WriteLine(e.ToString());

                        throw new InvalidOperationException($"Can't fund the traffic of \"{path}\"");
                    }
#pragma warning restore CA1031
                }
            }
        }
    }
}