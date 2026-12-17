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
using Etherna.Cli.Extensions;
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Etherna.Cli.Commands.Etherna
{
    [CommandDescription("Upload files and directories to Swarm", Details = """
        Without --postage, a new postage batch is bought: deep enough for the sources, and lasting
        the --ttl days at the current price. Its depth and its price in BZZ are shown first, and
        the purchase waits for a confirmation, unless --auto-purchase is given.
        """)]
    internal sealed class UploadCommand(
        IAuthenticationService authService,
        IFileService fileService,
        IGatewayService gatewayService,
        IPostageBatchService postageBatchService,
        IResultReporterService resultReporterService,
        TimeProvider timeProvider)
        : CommandBase<UploadCommandArguments, UploadCommandOptions>
    {
        // Consts.
        private const int UploadMaxRetry = 10;
        private static readonly TimeSpan UploadRetryTimeSpan = TimeSpan.FromSeconds(5);

        // Methods.
        protected override async Task ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            string[] paths = [.. Arguments.Sources.Values];

            // Start the report of the results, before anything can fail.
            await resultReporterService.StartReportAsync();

            // Authenticate user.
            await authService.SignInAsync(cancellationToken);
            
            // Search files and calculate required postage batch depth.
            var batchDepth = await postageBatchService.CalculatePostageBatchDepthAsync(
                paths,
                Options.CompactLevel.Value,
                Options.RedundancyLevel.Value,
                cancellationToken);
            
            // Identify postage batch to use.
            var postageBatchId = await postageBatchService.GetUsablePostageBatchAsync(
                batchDepth,
                TimeSpan.FromDays(Options.NewPostageTtlDays.Value),
                Options.NewPostageAutoPurchase.IsFound,
                Options.UsePostageBatchId.IsFound ? Options.UsePostageBatchId.Value : (PostageBatchId?)null,
                Options.NewPostageLabel.Value,
                cancellationToken);

            // Upload file.
            foreach (var path in paths)
            {
                IoService.WriteLine($"Uploading {path}...");
                
                var uploadSucceeded = false;
                SwarmReference reference = default!;
                try
                {
                    for (int i = 0; i < UploadMaxRetry && !uploadSucceeded; i++)
                    {
                        try
                        {
                            if (File.Exists(path)) //is a file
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
                                    pin: Options.Pin.IsFound,
                                    cancellationToken: cancellationToken);
                            }
                            else if (Directory.Exists(path)) //is a directory
                            {
                                reference = await gatewayService.UploadDirectoryAsync(
                                    path,
                                    postageBatchId,
                                    compactLevel: Options.CompactLevel.Value,
                                    redundancyLevel: Options.RedundancyLevel.Value,
                                    pin: Options.Pin.IsFound,
                                    cancellationToken: cancellationToken);
                            }
                            else //invalid path
                                throw new InvalidOperationException($"Path {path} is not valid");
                        
                            IoService.WriteLine($"Reference: {reference}");
                        
                            uploadSucceeded = true;
                        }
#pragma warning disable CA1031
                        //neither a canceled run nor a session over can succeed retrying
                        catch (Exception e) when (!cancellationToken.IsCancellationRequested && e.FindSessionEnded() is null)
                        {
                            IoService.WriteErrorLine($"Error uploading {path}");
                            IoService.WriteException(e);
                        
                            if (i + 1 < UploadMaxRetry)
                            {
                                IoService.WriteLine("Retry...");
                                await Task.Delay(UploadRetryTimeSpan, timeProvider, cancellationToken);
                            }
                        }
#pragma warning restore CA1031
                    }

                    if (!uploadSucceeded)
                        throw new InvalidOperationException($"Can't upload \"{path}\" after {UploadMaxRetry} retries");

                    if (Options.OfferDownload.IsFound)
                    {
                        try
                        {
                            await gatewayService.FundResourceDownloadAsync(reference.Hash, cancellationToken: cancellationToken);
                        }
                        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
                        {
                            throw new InvalidOperationException($"Can't fund the traffic of \"{path}\"", e);
                        }

                        IoService.WriteSuccessLine("Resource traffic funded");
                    }
                }
                //a canceled run reports no result of what it interrupted
                catch (Exception e) when (!cancellationToken.IsCancellationRequested)
                {
                    //with its reference, when it is the funding of an uploaded source that failed
                    await resultReporterService.ReportResultAsync(
                        CommandResult.Failed(e, path, uploadSucceeded ? reference : (SwarmReference?)null, postageBatchId));
                    throw;
                }

                await resultReporterService.ReportResultAsync(CommandResult.Uploaded(path, reference, postageBatchId));
            }
        }
    }
}