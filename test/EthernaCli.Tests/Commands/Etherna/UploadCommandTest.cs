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

using Etherna.Authentication.Native;
using Etherna.CliHelper.Commands;
using Etherna.CliHelper.Services;
using Etherna.Cli.Models.Domain;
using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli.Commands.Etherna
{
    public sealed class UploadCommandTest : IDisposable
    {
        // Consts.
        private const int BatchDepth = 20;
        private const string BatchIdString = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";
        private const string FileContent = "hello swarm";

        // Fields.
        private readonly Mock<IAuthenticationService> authServiceMock = new();
        private readonly PostageBatchId batchId = new(BatchIdString);
        private readonly SwarmReference directoryReference =
            new("2222222222222222222222222222222222222222222222222222222222222222");
        private readonly SwarmReference fileReference =
            new("1111111111111111111111111111111111111111111111111111111111111111");
        private readonly Mock<IGatewayService> gatewayServiceMock = new();
        private readonly Mock<IIoService> ioServiceMock = new();
        private readonly Mock<IPostageBatchService> postageBatchServiceMock = new();
        private readonly List<CommandResult> reportedResults = [];
        private readonly Mock<IResultReporterService> resultReporterServiceMock = new();
        private readonly TempDirectory tempDirectory = new();
        private readonly InstantTimeProvider timeProvider = new();
        private readonly List<string> uploadedFileContents = [];

        // Constructor and dispose.
        public UploadCommandTest()
        {
            gatewayServiceMock
                .Setup(g => g.UploadDirectoryAsync(
                    It.IsAny<string>(),
                    It.IsAny<PostageBatchId>(),
                    It.IsAny<ushort?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<bool?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<RedundancyLevel>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(directoryReference);
            SetupUploadFile().ReturnsAsync((Stream content, PostageBatchId _, ushort? _, string? _, string? _, bool _,
                bool? _, bool? _, string? _, string? _, RedundancyLevel _, CancellationToken _) =>
            {
                using var reader = new StreamReader(content, Encoding.UTF8, leaveOpen: true);
                uploadedFileContents.Add(reader.ReadToEnd());
                return fileReference;
            });
            postageBatchServiceMock
                .Setup(p => p.CalculatePostageBatchDepthAsync(
                    It.IsAny<string[]>(),
                    It.IsAny<ushort>(),
                    It.IsAny<RedundancyLevel>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(BatchDepth);
            postageBatchServiceMock
                .Setup(p => p.GetUsablePostageBatchAsync(
                    It.IsAny<int>(),
                    It.IsAny<TimeSpan>(),
                    It.IsAny<bool>(),
                    It.IsAny<PostageBatchId?>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(batchId);
            resultReporterServiceMock
                .Setup(r => r.ReportResultAsync(It.IsAny<CommandResult>()))
                .Callback<CommandResult>(reportedResults.Add);
        }

        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public void CommandArgsHelpString_AsksOneOrMoreSources()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            Assert.Equal("SOURCE [SOURCE ...]", command.CommandArgsHelpString);
            Assert.Equal("Upload files and directories to Swarm", command.Description);
        }

        [Fact]
        public async Task RunAsync_AsksABatchForTheDepthRequiredByTheSources()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath, directoryPath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.CalculatePostageBatchDepthAsync(
                    new[] { filePath, directoryPath },
                    0,
                    RedundancyLevel.None,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    BatchDepth,
                    TimeSpan.FromDays(365),
                    false,
                    null,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_DoesNotFundTheTrafficWhenNotAsked()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.FundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task RunAsync_FundsTheTrafficOfTheUploadedResource()
        {
            // Setup.
            //a compacted upload answers an encrypted reference, which its hash alone doesn't name
            var filePath = await WriteSourceFileAsync();
            var encryptedReference = new SwarmReference(
                "1111111111111111111111111111111111111111111111111111111111111111" +
                "3333333333333333333333333333333333333333333333333333333333333333");
            SetupUploadFile().ReturnsAsync(encryptedReference);
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["-c", "3", "-f", filePath], TestContext.Current.CancellationToken);

            // Assert.
            gatewayServiceMock.Verify(
                g => g.FundResourceDownloadAsync(encryptedReference, It.IsAny<CancellationToken>()),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic funded"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_PassesTheBatchToUse()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync(["--postage", BatchIdString, filePath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    BatchDepth,
                    TimeSpan.FromDays(365),
                    false,
                    batchId,
                    null,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_PassesTheOptionsToTheUpload()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync(
                ["-c", "3", "-r", "2", "--pin", "-A", "-l", "my-label", "-t", "30", filePath, directoryPath], TestContext.Current.CancellationToken);

            // Assert.
            postageBatchServiceMock.Verify(
                p => p.CalculatePostageBatchDepthAsync(
                    new[] { filePath, directoryPath },
                    3,
                    RedundancyLevel.Strong,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            postageBatchServiceMock.Verify(
                p => p.GetUsablePostageBatchAsync(
                    BatchDepth,
                    TimeSpan.FromDays(30),
                    true,
                    null,
                    "my-label",
                    It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.Verify(
                g => g.UploadFileAsync(
                    It.IsAny<Stream>(),
                    batchId,
                    (ushort)3,
                    "hello.txt",
                    "text/plain",
                    false,
                    true,
                    null,
                    null,
                    null,
                    RedundancyLevel.Strong,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            gatewayServiceMock.Verify(
                g => g.UploadDirectoryAsync(
                    directoryPath,
                    batchId,
                    (ushort)3,
                    true,
                    null,
                    null,
                    null,
                    RedundancyLevel.Strong,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task RunAsync_ReportsASourceUploadedWhileTheRunIsCanceled()
        {
            // Setup.
            //the cancellation arrives when the source is already uploaded: its line is written anyway
            var filePath = await WriteSourceFileAsync();
            var outputFilePath = tempDirectory.GetPath("results.jsonl");
            using var cancellation = new CancellationTokenSource();
            SetupUploadFile().ReturnsAsync(() =>
            {
                cancellation.Cancel();
                return fileReference;
            });
            var command = BuildCommand(new JsonResultReporterService(
                ioServiceMock.Object,
                new JsonResultReporterServiceOptions { OutputFilePath = outputFilePath },
                timeProvider));

            // Action.
            await command.RunAsync([filePath], cancellation.Token);

            // Assert.
            var line = Assert.Single(await File.ReadAllLinesAsync(outputFilePath, TestContext.Current.CancellationToken));
            Assert.Contains($"\"SwarmReference\":\"{fileReference}\"", line, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_ReportsTheResultOfEverySource()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath, directoryPath], TestContext.Current.CancellationToken);

            // Assert.
            Assert.Equal(2, reportedResults.Count);
            Assert.All(reportedResults, r =>
            {
                Assert.Equal(CommandResultOutcome.Uploaded, r.Outcome);
                Assert.Null(r.Exception);
                Assert.Equal(batchId, r.PostageBatchId);
            });
            Assert.Equal([filePath, directoryPath], reportedResults.Select(r => r.Source));
            Assert.Equal([fileReference, directoryReference], reportedResults.Select(r => r.Reference));
        }

        [Fact]
        public async Task RunAsync_RetriesAFailedUpload()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var failures = 0;
            SetupUploadFile().Returns(() => failures++ == 0
                ? Task.FromException<SwarmReference>(new HttpRequestException("gateway unavailable"))
                : Task.FromResult(fileReference));
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath], TestContext.Current.CancellationToken);

            // Assert.
            VerifyUploadedFile(Times.Exactly(2));
            Assert.Equal([TimeSpan.FromSeconds(5)], timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine($"Error uploading {filePath}"), Times.Once);
            ioServiceMock.Verify(
                io => io.WriteException(It.Is<HttpRequestException>(e => e.Message == "gateway unavailable")),
                Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {fileReference}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_RetriesNoUploadOfACanceledRun()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            using var cancellation = new CancellationTokenSource();
            SetupUploadFile().Returns(() =>
            {
                cancellation.Cancel();
                return Task.FromException<SwarmReference>(new TaskCanceledException());
            });
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => command.RunAsync([filePath], cancellation.Token));
            VerifyUploadedFile(Times.Once());
            Assert.Empty(timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);

            //a canceled run reports no result of the source it interrupted
            Assert.Empty(reportedResults);
        }

        [Fact]
        public async Task RunAsync_RetriesNoUploadWhenTheSessionIsOver()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            SetupUploadFile().ThrowsAsync(
                new EthernaSessionEndedException("The session is over, sign in again: invalid_grant"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<EthernaSessionEndedException>(
                () => command.RunAsync([filePath], TestContext.Current.CancellationToken));
            VerifyUploadedFile(Times.Once());
            Assert.Empty(timeProvider.Delays);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.IsAny<string>()), Times.Never);

            //the source failed, as with any other failure
            Assert.Same(exception, Assert.Single(reportedResults).Exception);
        }

        [Fact]
        public async Task RunAsync_SignsInTheUser()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath], TestContext.Current.CancellationToken);

            // Assert.
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RunAsync_StartsTheReportBeforeAnythingElse()
        {
            // Setup.
            //the output of the results can't be written: nothing is bought nor uploaded for a run without results
            var filePath = await WriteSourceFileAsync();
            resultReporterServiceMock
                .Setup(r => r.StartReportAsync())
                .ThrowsAsync(new DirectoryNotFoundException("no such directory"));
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<DirectoryNotFoundException>(
                () => command.RunAsync([filePath], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
            postageBatchServiceMock.VerifyNoOtherCalls();
            VerifyUploadedFile(Times.Never());
        }

        [Fact]
        public async Task RunAsync_ThrowsWhenTheFundingOfTheTrafficFails()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            gatewayServiceMock
                .Setup(g => g.FundResourceDownloadAsync(It.IsAny<SwarmReference>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync(["-f", filePath, directoryPath], TestContext.Current.CancellationToken));
            Assert.Equal($"Can't fund the traffic of \"{filePath}\"", exception.Message);
            Assert.Equal("gateway unavailable", Assert.IsType<HttpRequestException>(exception.InnerException).Message);
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {fileReference}"), Times.Once);
            ioServiceMock.Verify(io => io.WriteSuccessLine("Resource traffic funded"), Times.Never);

            //the command stops at the first source that fails
            VerifyUploadedDirectory(directoryPath, Times.Never());

            //and reports it failed, with the reference of its upload
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);
            Assert.Equal(batchId, reportedResult.PostageBatchId);
            Assert.Equal(fileReference, reportedResult.Reference);
            Assert.Equal(filePath, reportedResult.Source);
        }

        [Fact]
        public async Task RunAsync_ThrowsWhenTheUploadKeepsFailing()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            SetupUploadFile().ThrowsAsync(new HttpRequestException("gateway unavailable"));
            var command = BuildCommand();

            // Assert.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => command.RunAsync([filePath, directoryPath], TestContext.Current.CancellationToken));
            Assert.Equal($"Can't upload \"{filePath}\" after 10 retries", exception.Message);
            VerifyUploadedFile(Times.Exactly(10));

            //no wait follows the last attempt
            Assert.Equal(Enumerable.Repeat(TimeSpan.FromSeconds(5), 9), timeProvider.Delays);

            //the command stops at the first source that fails
            VerifyUploadedDirectory(directoryPath, Times.Never());

            //and reports it failed, once, with no reference
            var reportedResult = Assert.Single(reportedResults);
            Assert.Equal(CommandResultOutcome.Failed, reportedResult.Outcome);
            Assert.Same(exception, reportedResult.Exception);
            Assert.Equal(batchId, reportedResult.PostageBatchId);
            Assert.Null(reportedResult.Reference);
            Assert.Equal(filePath, reportedResult.Source);
        }

        [Fact]
        public async Task RunAsync_ThrowsWithoutSources()
        {
            // Setup.
            var command = BuildCommand();

            // Assert.
            await Assert.ThrowsAsync<CommandLineException>(() => command.RunAsync(["-A"], TestContext.Current.CancellationToken));
            authServiceMock.Verify(a => a.SignInAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task RunAsync_UploadsADirectory()
        {
            // Setup.
            var directoryPath = await WriteSourceDirectoryAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([directoryPath], TestContext.Current.CancellationToken);

            // Assert.
            VerifyUploadedDirectory(directoryPath, Times.Once());
            ioServiceMock.Verify(io => io.WriteLine($"Uploading {directoryPath}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {directoryReference}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_UploadsAFile()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath], TestContext.Current.CancellationToken);

            // Assert.
            VerifyUploadedFile(Times.Once());
            Assert.Equal([FileContent], uploadedFileContents);
            ioServiceMock.Verify(io => io.WriteLine($"Uploading {filePath}..."), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {fileReference}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_UploadsEverySource()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var directoryPath = await WriteSourceDirectoryAsync();
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath, directoryPath], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {fileReference}"), Times.Once);
            ioServiceMock.Verify(io => io.WriteLine($"Reference: {directoryReference}"), Times.Once);
        }

        [Fact]
        public async Task RunAsync_WritesTheRetriesOnTheIoService()
        {
            // Setup.
            var filePath = await WriteSourceFileAsync();
            var failures = 0;
            SetupUploadFile().Returns(() => failures++ == 0
                ? Task.FromException<SwarmReference>(new HttpRequestException("gateway unavailable"))
                : Task.FromResult(fileReference));
            var command = BuildCommand();

            // Action.
            await command.RunAsync([filePath], TestContext.Current.CancellationToken);

            // Assert.
            ioServiceMock.Verify(io => io.WriteLine("Retry..."), Times.Once);
        }

        // Helpers.
        private UploadCommand BuildCommand(IResultReporterService? resultReporterService = null) =>
            CommandFactory.Create<UploadCommand>(ioServiceMock.Object, services =>
            {
                services.AddSingleton(authServiceMock.Object);
                services.AddSingleton<IFileService, FileService>();
                services.AddSingleton(gatewayServiceMock.Object);
                services.AddSingleton(postageBatchServiceMock.Object);
                services.AddSingleton(resultReporterService ?? resultReporterServiceMock.Object);
                services.AddSingleton<TimeProvider>(timeProvider);
            });

        private Moq.Language.Flow.ISetup<IGatewayService, Task<SwarmReference>> SetupUploadFile() =>
            gatewayServiceMock.Setup(g => g.UploadFileAsync(
                It.IsAny<Stream>(),
                It.IsAny<PostageBatchId>(),
                It.IsAny<ushort?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<bool>(),
                It.IsAny<bool?>(),
                It.IsAny<bool?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<RedundancyLevel>(),
                It.IsAny<CancellationToken>()));

        private void VerifyUploadedDirectory(string directoryPath, Times times) =>
            gatewayServiceMock.Verify(
                g => g.UploadDirectoryAsync(
                    directoryPath,
                    batchId,
                    (ushort)0,
                    false,
                    null,
                    null,
                    null,
                    RedundancyLevel.None,
                    It.IsAny<CancellationToken>()),
                times);

        private void VerifyUploadedFile(Times times) =>
            gatewayServiceMock.Verify(
                g => g.UploadFileAsync(
                    It.IsAny<Stream>(),
                    batchId,
                    (ushort)0,
                    "hello.txt",
                    "text/plain",
                    false,
                    false,
                    null,
                    null,
                    null,
                    RedundancyLevel.None,
                    It.IsAny<CancellationToken>()),
                times);

        private async Task<string> WriteSourceDirectoryAsync()
        {
            var directoryPath = tempDirectory.GetPath("site");
            Directory.CreateDirectory(directoryPath);
            await File.WriteAllTextAsync(Path.Combine(directoryPath, "index.html"), "<html></html>");
            return directoryPath;
        }

        private async Task<string> WriteSourceFileAsync()
        {
            var filePath = tempDirectory.GetPath("hello.txt");
            await File.WriteAllTextAsync(filePath, FileContent);
            return filePath;
        }
    }
}
