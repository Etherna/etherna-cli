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
using Etherna.SwarmSdk.Models;
using Moq;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Services
{
    public sealed class JsonResultReporterServiceTest : IDisposable
    {
        // Consts.
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";
        private const string ReferenceString = "1111111111111111111111111111111111111111111111111111111111111111";

        // Fields.
        private readonly PostageBatchId batchId = new(BatchIdString);
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly SwarmReference reference = new(ReferenceString);
        private readonly TempDirectory tempDirectory = new();
        private readonly InstantTimeProvider timeProvider = new();

        // Dispose.
        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public async Task ReportResultAsync_WritesEachResultAsALineAsSoonAsItIsReported()
        {
            // Setup.
            var outputFilePath = tempDirectory.GetPath("results.jsonl");
            var resultReporterService = BuildResultReporterService(outputFilePath);
            await resultReporterService.StartReportAsync();

            // Action.
            await resultReporterService.ReportResultAsync(CommandResult.Uploaded("first.txt", reference, batchId));
            var linesAfterTheFirstResult = await File.ReadAllLinesAsync(outputFilePath, TestContext.Current.CancellationToken);
            timeProvider.Advance(TimeSpan.FromSeconds(90));
            await resultReporterService.ReportResultAsync(CommandResult.Failed(new InvalidOperationException("upload failed"), "second.txt", postageBatchId: batchId));

            // Assert.
            //a run ending now leaves the results of what it did
            Assert.Single(linesAfterTheFirstResult);

            //every line has the same keys, in the same order, null when they don't apply
            Assert.Equal(
                [
                    $$"""{"Outcome":"uploaded","CompletedDateTimeUtc":"1970-01-01T00:00:00Z","Source":"first.txt","SwarmReference":"{{ReferenceString}}","PostageBatchId":"{{BatchIdString}}","Error":null}""",
                    $$"""{"Outcome":"failed","CompletedDateTimeUtc":"1970-01-01T00:01:30Z","Source":"second.txt","SwarmReference":null,"PostageBatchId":"{{BatchIdString}}","Error":"upload failed"}"""
                ],
                await File.ReadAllLinesAsync(outputFilePath, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ReportResultAsync_WritesNothingWithoutAnOutputFile()
        {
            // Setup.
            var resultReporterService = BuildResultReporterService(null);
            await resultReporterService.StartReportAsync();

            // Action.
            await resultReporterService.ReportResultAsync(CommandResult.PostageBatchCreated(batchId));

            // Assert.
            Assert.Empty(Directory.GetFiles(tempDirectory.DirPath));
            ioServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ReportResultAsync_WritesTheChunksAndThePostageBatchCreated()
        {
            // Setup.
            var outputFilePath = tempDirectory.GetPath("results.jsonl");
            var resultReporterService = BuildResultReporterService(outputFilePath);
            await resultReporterService.StartReportAsync();

            // Action.
            await resultReporterService.ReportResultAsync(CommandResult.ChunksCreated("source", reference));
            await resultReporterService.ReportResultAsync(CommandResult.PostageBatchCreated(batchId));

            // Assert.
            Assert.Equal(
                [
                    $$"""{"Outcome":"created","CompletedDateTimeUtc":"1970-01-01T00:00:00Z","Source":"source","SwarmReference":"{{ReferenceString}}","PostageBatchId":null,"Error":null}""",
                    $$"""{"Outcome":"created","CompletedDateTimeUtc":"1970-01-01T00:00:00Z","Source":null,"SwarmReference":null,"PostageBatchId":"{{BatchIdString}}","Error":null}"""
                ],
                await File.ReadAllLinesAsync(outputFilePath, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ReportResultAsync_WritesTheResultsOnTheStandardOutputAsData()
        {
            // Setup.
            var resultReporterService = BuildResultReporterService(JsonResultReporterServiceOptions.StandardOutputPath);
            await resultReporterService.StartReportAsync();

            // Action.
            await resultReporterService.ReportResultAsync(CommandResult.ChunksCreated("source", reference));

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteDataLine($$"""{"Outcome":"created","CompletedDateTimeUtc":"1970-01-01T00:00:00Z","Source":"source","SwarmReference":"{{ReferenceString}}","PostageBatchId":null,"Error":null}"""),
                Times.Once);
            ioServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task StartReportAsync_LeavesTheFileWithTheResultsOfTheRunAlone()
        {
            // Setup.
            var outputFilePath = tempDirectory.GetPath("results.jsonl");
            await File.WriteAllTextAsync(
                outputFilePath,
                "the results of the run before\n",
                TestContext.Current.CancellationToken);
            var resultReporterService = BuildResultReporterService(outputFilePath);

            // Action.
            await resultReporterService.StartReportAsync();

            // Assert.
            Assert.Equal("", await File.ReadAllTextAsync(outputFilePath, TestContext.Current.CancellationToken));
        }

        // Helpers.
        private JsonResultReporterService BuildResultReporterService(string? outputFilePath) =>
            new(
                ioServiceMock.Object,
                new JsonResultReporterServiceOptions { OutputFilePath = outputFilePath },
                timeProvider);
    }
}
