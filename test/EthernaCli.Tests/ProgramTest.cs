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
using Etherna.Authentication.Native.CodeFlow;
using Etherna.Cli.Exceptions;
using Etherna.Cli.Services;
using Etherna.CliHelper.Services;
using Etherna.SwarmSdk;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Etherna.Cli
{
    //the program writes on the console
    [Collection(ConsoleCollection.Name)]
    public sealed class ProgramTest : IDisposable
    {
        // Consts.
        private const string ResourceRef = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";

        // Fields.
        private readonly StringWriter error = new();
        private readonly TextWriter originalError = Console.Error;
        private readonly TextWriter originalOut = Console.Out;
        private readonly StringWriter output = new();

        // Constructor and dispose.
        public ProgramTest()
        {
            Console.SetOut(output);
            Console.SetError(error);
        }

        public void Dispose()
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            output.Dispose();
            error.Dispose();
        }

        // Tests.
        [Theory]
        [InlineData(EthernaNativeDefaults.ApiKeyAuthenticationScheme)]
        [InlineData(EthernaNativeDefaults.CodeAuthenticationScheme)]
        public async Task ConfigureServices_AsksTheScopeOfTheGatewayAtSignIn(string authenticationScheme)
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            Program.ConfigureServices(services, Mock.Of<IIoService>(), ["upload", "source"]);

            // Assert.
            await using var serviceProvider = services.BuildServiceProvider();
            var openIdConnectOptions = serviceProvider
                .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
                .Get(authenticationScheme);
            Assert.Contains("userApi.gateway", openIdConnectOptions.Scope);
        }

        [Theory]
        [InlineData("-k", "id.secret", "--bee", "--dry", "--gateway-url", "http://localhost:1633/", "upload", "source")]
        [InlineData("upload", "-k", "id.secret", "--bee", "--dry", "--gateway-url", "http://localhost:1633/", "source")]
        [InlineData("resource", "--bee", "-k", "id.secret", "pin", "--gateway-url", "http://localhost:1633/", "--dry", ResourceRef)]
        public async Task ConfigureServices_ConfiguresTheClientsWithTheRootOptionsWhereverGiven(params string[] args)
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            Program.ConfigureServices(services, Mock.Of<IIoService>(), args);

            // Assert.
            await using var serviceProvider = services.BuildServiceProvider();
            var swarmClient = serviceProvider.GetRequiredService<ISwarmClient>();
            Assert.Equal(new Uri("http://localhost:1633/"), swarmClient.NodeUrl);
            Assert.Equal(SwarmClients.Bee, swarmClient.ApiCompatibility);
            Assert.True(swarmClient.IsDryMode);
            Assert.Equal("id.secret", serviceProvider.GetRequiredService<AuthenticationServiceOptions>().ApiKey);
        }

        [Fact]
        public async Task ConfigureServices_ShowsTheUrlOfTheBrowserSignIn()
        {
            // Setup.
            const string signInUrl = "https://sso.etherna.io/connect/authorize?client_id=cli";
            var ioServiceMock = new Mock<IIoService>();
            var services = new ServiceCollection();
            Program.ConfigureServices(services, ioServiceMock.Object, ["upload", "source"]);
            await using var serviceProvider = services.BuildServiceProvider();
            var signInUrlCallback = serviceProvider
                .GetRequiredService<IOptions<EthernaCodeSignInServiceOptions>>()
                .Value.SignInUrlCallback;

            // Action.
            Assert.NotNull(signInUrlCallback);
            signInUrlCallback(signInUrl);

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteLine(It.Is<string?>(l => l != null && l.Contains($"  {signInUrl}"))),
                Times.Once);
        }

        [Theory]
        [InlineData("--api-key", "id.secret")]
        [InlineData("--api-key-file", "missing.txt")] //read only by a command that signs in
        public async Task Main_AcceptsEveryRootOptionBeforeTheFirstCommand(params string[] apiKeyArgs)
        {
            // Action.
            await Program.Main(
            [
                .. apiKeyArgs, "--bee", "--dry", "--gateway-url", "http://localhost:1633/", "--ignore-update",
                "chunk", "create", "--help"
            ]);

            // Assert.
            Assert.Contains("Usage:  etherna chunk create [OPTIONS] SOURCE OUTPUT_DIR", output.ToString());
            Assert.Equal("", error.ToString());
        }

        [Fact]
        public async Task Main_EndsARunCanceledBySigTermWithItsExitCode()
        {
            // Setup.
            Assert.SkipWhen(OperatingSystem.IsWindows(), "The signal is sent with kill");
            //a gateway that accepts the download and never answers
            using var gateway = new TcpListener(IPAddress.Loopback, 0);
            gateway.Start();
            var gatewayUrl = $"http://127.0.0.1:{((IPEndPoint)gateway.LocalEndpoint).Port}/";
            using var tempDirectory = new TempDirectory();
            using var process = StartProgramProcess(
                "-i", "--gateway-url", gatewayUrl, "download", "-a", "-o", tempDirectory.DirPath, ResourceRef);
            try
            {
                var errorTask = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
                var outputTask = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
                using var download = await gateway.AcceptTcpClientAsync(TestContext.Current.CancellationToken);

                // Action.
                using var kill = Process.Start("kill", ["-TERM", process.Id.ToString(CultureInfo.InvariantCulture)]);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                await process.WaitForExitAsync(timeout.Token);

                // Assert.
                Assert.Equal(143, process.ExitCode);
                //the log of the run ends with the cancellation, and the download wrote no data
                Assert.EndsWith(
                    "\nCanceled.",
                    (await errorTask).ReplaceLineEndings("\n").TrimEnd(),
                    StringComparison.Ordinal);
                Assert.Equal("", await outputTask);
                Assert.Empty(Directory.GetFiles(tempDirectory.DirPath));
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill();
            }
        }

        [Fact]
        public async Task Main_ExitsWithAnErrorCodeWhenTheArgsAreNotValid()
        {
            // Action.
            var exitCode = await RunProgramProcessAsync("upload", "--not-an-option", "source");

            // Assert.
            Assert.Equal(1, exitCode);
        }

        [Fact]
        public async Task Main_ExitsWithZeroAfterTheHelp()
        {
            // Action.
            var exitCode = await RunProgramProcessAsync("--help");

            // Assert.
            Assert.Equal(0, exitCode);
        }

        [Theory]
        [InlineData("-i", "--help")]
        [InlineData("--help", "-i")]
        [InlineData("-h", "--bee")]
        public async Task Main_PrintsTheHelpAskedTogetherWithARootOption(params string[] args)
        {
            // Action.
            await Program.Main(args);

            // Assert.
            Assert.Contains("Usage:  etherna [OPTIONS] COMMAND", output.ToString());
            Assert.DoesNotContain("Exception", output.ToString());
        }

        [Fact]
        public async Task Main_PrintsTheHelpEmbeddedInTheReadme()
        {
            // Setup.
            var readmeLines = await File.ReadAllLinesAsync(Path.Combine(FindRepositoryPath(), "README.md"), TestContext.Current.CancellationToken);
            var readmeHelpLines = readmeLines
                .SkipWhile(l => l != "```").Skip(1)
                .TakeWhile(l => l != "```");

            // Action.
            await Program.Main(["--help"]);

            // Assert.
            Assert.Equal(
                string.Join('\n', readmeHelpLines).Trim(),
                output.ToString().ReplaceLineEndings("\n").Trim());
        }

        [Theory]
        [InlineData(new string[0], "Usage:  etherna [OPTIONS] COMMAND")]
        [InlineData(new[] { "-h" }, "Usage:  etherna [OPTIONS] COMMAND")]
        [InlineData(new[] { "--help" }, "Usage:  etherna [OPTIONS] COMMAND")]
        [InlineData(new[] { "chunk" }, "Usage:  etherna chunk [OPTIONS] COMMAND")]
        [InlineData(new[] { "chunk", "create" }, "Usage:  etherna chunk create [OPTIONS] SOURCE OUTPUT_DIR")]
        [InlineData(new[] { "chunk", "upload", "-h" }, "Usage:  etherna chunk upload [OPTIONS] CHUNK_DIR")]
        [InlineData(new[] { "download", "--help" }, "Usage:  etherna download [OPTIONS] RESOURCE")]
        [InlineData(new[] { "login", "--help" }, "Usage:  etherna login [OPTIONS]")]
        [InlineData(new[] { "logout", "-h" }, "Usage:  etherna logout [OPTIONS]")]
        [InlineData(new[] { "postage" }, "Usage:  etherna postage [OPTIONS] COMMAND")]
        [InlineData(new[] { "postage", "create" }, "Usage:  etherna postage create OPTIONS")]
        [InlineData(new[] { "postage", "info" }, "Usage:  etherna postage info [OPTIONS] POSTAGE_ID")]
        [InlineData(new[] { "resource" }, "Usage:  etherna resource [OPTIONS] COMMAND")]
        [InlineData(new[] { "resource", "defund" }, "Usage:  etherna resource defund [OPTIONS] RESOURCE_REF")]
        [InlineData(new[] { "resource", "fund" }, "Usage:  etherna resource fund [OPTIONS] RESOURCE_REF")]
        [InlineData(new[] { "resource", "list", "--help" }, "Usage:  etherna resource list [OPTIONS]")]
        [InlineData(new[] { "resource", "pin" }, "Usage:  etherna resource pin [OPTIONS] RESOURCE_REF")]
        [InlineData(new[] { "resource", "unpin" }, "Usage:  etherna resource unpin [OPTIONS] RESOURCE_REF")]
        [InlineData(new[] { "upload" }, "Usage:  etherna upload [OPTIONS] SOURCE [SOURCE ...]")]
        public async Task Main_PrintsTheHelpOfEveryCommand(string[] args, string expectedUsage)
        {
            // Action.
            var exitCode = await Program.Main(args);

            // Assert.
            Assert.Equal(0, exitCode);
            Assert.Contains(expectedUsage, output.ToString());
            Assert.DoesNotContain("Exception", output.ToString());
            Assert.Equal("", error.ToString());
        }

        [Fact]
        public async Task Main_ReportsAGatewayUrlNotValid()
        {
            // Action.
            var exception = await Record.ExceptionAsync(
                () => Program.Main(["--gateway-url", "not a url", "chunk", "--help"]));

            // Assert.
            Assert.Null(exception);
            Assert.DoesNotContain("Usage:", output.ToString());
            Assert.Contains(
                "etherna: 'not a url' is not an absolute http or https url for --gateway-url.",
                output.ToString() + error);
        }

        [Fact]
        public async Task Main_ReportsOnceTheApiKeyGivenWithItsFile()
        {
            // Action.
            var exitCode = await Program.Main(
                ["-k", "id.secret", "--api-key-file", "key.txt", "chunk", "create", "source", "chunks"]);

            // Assert.
            Assert.Equal(1, exitCode);
            Assert.Equal(
                """
                etherna chunk create: invalid options:
                  -k, --api-key-file are mutual exclusive.
                """,
                error.ToString().ReplaceLineEndings("\n").Trim());
            Assert.Equal("", output.ToString());
        }

        [Fact]
        public async Task Main_ReportsTheViolatedRequirementsOfTheOptions()
        {
            // Action.
            await Program.Main(["postage", "create", "--depth", "16"]);

            // Assert.
            var writtenOutput = output.ToString() + error;
            Assert.StartsWith("etherna postage create: invalid options:", writtenOutput, StringComparison.Ordinal);
            Assert.Contains("--amount, --ttl at least one is required.", writtenOutput);
            Assert.Contains("--depth has value in range [17, 47].", writtenOutput);
            Assert.DoesNotContain("   at ", writtenOutput);
        }

        [Theory]
        [InlineData("--not-an-option")]
        [InlineData("upload", "--not-an-option", "source")]
        [InlineData("postage", "create", "--depth", "16")]
        public async Task Main_ReturnsAnErrorCodeWhenTheArgsAreNotValid(params string[] args)
        {
            // Action.
            var exitCode = await Program.Main(args);

            // Assert.
            Assert.Equal(1, exitCode);
        }

        [Fact]
        public async Task Main_StampsTheLinesOfTheRunButTheBanner()
        {
            // Setup.
            using var tempDirectory = new TempDirectory();
            var sourcePath = tempDirectory.GetPath("source.txt");
            await File.WriteAllTextAsync(sourcePath, "Etherna CLI", TestContext.Current.CancellationToken);

            // Action.
            //-i keeps the update check off GitHub
            var exitCode = await Program.Main(["-i", "chunk", "create", sourcePath, tempDirectory.GetPath("chunks")]);

            // Assert.
            Assert.Equal(0, exitCode);
            //the log is on the standard error: the command writes no data on the standard output
            Assert.Equal("", output.ToString());
            var lines = error.ToString().ReplaceLineEndings("\n").Split('\n');
            Assert.StartsWith("Etherna CLI (v", lines[0], StringComparison.Ordinal);
            Assert.Equal("", lines[1]);
            Assert.Matches(@"^\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}\] Created \d+ chunks$", lines[2]);
        }

        [Fact]
        public async Task Main_WritesAnUnexpectedErrorInFullOnTheStandardError()
        {
            // Setup.
            using var tempDirectory = new TempDirectory();

            // Action.
            //-i keeps the update check off GitHub
            var exitCode = await Program.Main(
                ["-i", "chunk", "create", tempDirectory.GetPath("missing"), tempDirectory.GetPath("chunks")]);

            // Assert.
            Assert.Equal(1, exitCode);
            //after the log of the run, on a line of its own that no time stamp starts
            Assert.Contains(
                "\nSystem.IO.FileNotFoundException: Source path does not exist",
                error.ToString().ReplaceLineEndings("\n"),
                StringComparison.Ordinal);
            Assert.Contains("   at ", error.ToString());
            Assert.Equal("", output.ToString());
        }

        [Theory]
        [InlineData("etherna upload: '--not-an-option' is not a valid option.", "upload", "--not-an-option", "source")]
        [InlineData("etherna: '--not-an-option' is not a valid option.", "--not-an-option")]
        public async Task Main_WritesOnlyTheMessageOfAnErrorInTheArgs(string expectedMessage, params string[] args)
        {
            // Action.
            await Program.Main(args);

            // Assert.
            //on the standard error, which leaves the output to the data
            Assert.Equal(expectedMessage, error.ToString().Trim());
            Assert.Equal("", output.ToString());
        }

        [Fact]
        public async Task Main_WritesTheResultsOnTheStandardOutputWhenAsked()
        {
            // Setup.
            using var tempDirectory = new TempDirectory();
            var sourcePath = tempDirectory.GetPath("source.txt");
            await File.WriteAllTextAsync(sourcePath, "Etherna CLI", TestContext.Current.CancellationToken);

            // Action.
            //-i keeps the update check off GitHub
            var exitCode = await Program.Main(
                ["-i", "-w", "-", "chunk", "create", sourcePath, tempDirectory.GetPath("chunks")]);

            // Assert.
            Assert.Equal(0, exitCode);

            //the line of the result is all the standard output: the log of the run is on the standard error
            using var result = JsonDocument.Parse(output.ToString());
            Assert.Equal("created", result.RootElement.GetProperty("Outcome").GetString());
            Assert.Equal(sourcePath, result.RootElement.GetProperty("Source").GetString());
            Assert.Contains(
                $"Root reference: {result.RootElement.GetProperty("SwarmReference").GetString()}",
                error.ToString(),
                StringComparison.Ordinal);
        }

        [Fact]
        public async Task RunAsync_CancelsTheRunAtTheFirstCancelKey()
        {
            // Setup.
            var cancelKeyPress = CreateCancelKeyPress();
            var ioServiceMock = new Mock<IIoService>();
            //the key is pressed while the etherna command runs, before its sub command
            ioServiceMock.Setup(io => io.WriteLine(It.Is<string?>(v => v != null && v.StartsWith("Etherna CLI", StringComparison.Ordinal)), false))
                .Callback(() => ioServiceMock.Raise(io => io.CancelKeyPress += null, cancelKeyPress));
            using var cancellation = new CancellationTokenSource();

            // Action.
            var exitCode = await RunChunkCreateAsync(ioServiceMock.Object, cancellation);

            // Assert.
            Assert.True(cancelKeyPress.Cancel); //the process keeps running, to end the run
            Assert.Equal(130, exitCode);
            ioServiceMock.Verify(io => io.WriteErrorLine("Canceled.", false), Times.Once);
        }

        [Fact]
        public async Task RunAsync_EndsTheProcessAtTheSecondCancelKey()
        {
            // Setup.
            var firstCancelKeyPress = CreateCancelKeyPress();
            var secondCancelKeyPress = CreateCancelKeyPress();
            var ioServiceMock = new Mock<IIoService>();
            ioServiceMock.Setup(io => io.WriteLine(It.Is<string?>(v => v != null && v.StartsWith("Etherna CLI", StringComparison.Ordinal)), false))
                .Callback(() =>
                {
                    ioServiceMock.Raise(io => io.CancelKeyPress += null, firstCancelKeyPress);
                    ioServiceMock.Raise(io => io.CancelKeyPress += null, secondCancelKeyPress);
                });
            using var cancellation = new CancellationTokenSource();

            // Action.
            await RunChunkCreateAsync(ioServiceMock.Object, cancellation);

            // Assert.
            Assert.True(firstCancelKeyPress.Cancel);
            Assert.False(secondCancelKeyPress.Cancel);
        }

        [Fact]
        public async Task RunAsync_ReportsACanceledRun()
        {
            // Setup.
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            // Action.
            var exitCode = await RunChunkCreateAsync(new ConsoleIoService(), cancellation);

            // Assert.
            Assert.Equal(130, exitCode);
            Assert.Equal("Canceled.", error.ToString().Trim());
            Assert.DoesNotContain("Exception", output.ToString());
        }

        [Fact]
        public async Task RunAsync_StopsListeningToTheCancelKeyAfterTheRun()
        {
            // Setup.
            var cancelKeyPress = CreateCancelKeyPress();
            var ioServiceMock = new Mock<IIoService>();
            using var cancellation = new CancellationTokenSource();
            await Program.RunAsync(["--help"], ioServiceMock.Object, cancellation);

            // Action.
            ioServiceMock.Raise(io => io.CancelKeyPress += null, cancelKeyPress);

            // Assert.
            Assert.False(cancelKeyPress.Cancel);
            Assert.False(cancellation.IsCancellationRequested);
        }

        [Fact]
        public async Task RunAsync_WritesOnTheIoServiceOfTheRun()
        {
            // Setup.
            using var tempDirectory = new TempDirectory();
            var ioServiceMock = new Mock<IIoService>();
            using var cancellation = new CancellationTokenSource();

            // Action.
            //-i keeps the update check off GitHub
            var exitCode = await Program.RunAsync(
                ["-i", "chunk", "create", tempDirectory.GetPath("missing"), tempDirectory.GetPath("chunks")],
                ioServiceMock.Object,
                cancellation);

            // Assert.
            //the commands write through it, and the error is reported on it
            Assert.Equal(1, exitCode);
            ioServiceMock.Verify(io => io.WriteLine(It.Is<string?>(v => v != null && v.StartsWith("Etherna CLI", StringComparison.Ordinal)), false), Times.Once);
            ioServiceMock.Verify(io => io.WriteErrorLine(It.Is<string>(v => v.StartsWith("System.IO.FileNotFoundException: Source path does not exist", StringComparison.Ordinal)), false), Times.Once);
            Assert.Equal("", output.ToString());
            Assert.Equal("", error.ToString());
        }

        [Fact]
        public void WriteRunError_ReportsAFailedSignInByItsMessage()
        {
            // Setup.
            const string message = """
                Error during authentication: Failed to open the system browser: the browser opener exited with code 3.
                Without a browser, sign in with --api-key or --api-key-file.
                """;
            var ioServiceMock = new Mock<IIoService>();

            // Action.
            Program.WriteRunError(
                ioServiceMock.Object,
                new SignInException(message, new InvalidOperationException("Error during authentication")));

            // Assert.
            //without the stack trace
            ioServiceMock.Verify(io => io.WriteErrorLine(message, false), Times.Once);
            ioServiceMock.VerifyNoOtherCalls();
        }

        [Fact]
        public void WriteRunError_ReportsAnArgumentExceptionWhole()
        {
            // Setup.
            //an ArgumentException of the run is not a mistake in the args
            var exception = new ArgumentException("Value cannot be null. (Parameter 'batchId')");
            var ioServiceMock = new Mock<IIoService>();

            // Action.
            Program.WriteRunError(ioServiceMock.Object, exception);

            // Assert.
            //with its type and its stack trace, as any other error of the run
            ioServiceMock.Verify(io => io.WriteErrorLine(exception.ToString(), false), Times.Once);
            ioServiceMock.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("thrown")]
        [InlineData("wrapped")]
        [InlineData("aggregated")]
        public void WriteRunError_ReportsTheEndOfTheSession(string shape)
        {
            // Setup.
            var sessionEnded = new EthernaSessionEndedException("The session is over, sign in again: invalid_grant");
            Exception exception = shape switch
            {
                "thrown" => sessionEnded,
                "wrapped" => new InvalidOperationException("Can't fund the traffic", sessionEnded),
                _ => new AggregateException(new HttpRequestException("Connection refused"), sessionEnded)
            };
            var ioServiceMock = new Mock<IIoService>();

            // Action.
            Program.WriteRunError(ioServiceMock.Object, exception);

            // Assert.
            ioServiceMock.Verify(
                io => io.WriteErrorLine("The session is over: sign in again, with 'etherna login' to keep the new session", false),
                Times.Once);
        }

        // Helpers.
        /// <summary>
        /// Create the args of a Ctrl+C pressed, whose constructor is not public
        /// </summary>
        private static ConsoleCancelEventArgs CreateCancelKeyPress() =>
            (ConsoleCancelEventArgs)Activator.CreateInstance(
                typeof(ConsoleCancelEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                [ConsoleSpecialKey.ControlC],
                CultureInfo.InvariantCulture)!;

        private static string FindRepositoryPath()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "EthernaCli.sln")))
                directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Can't find the repository");
        }

        /// <summary>
        /// Run chunk create on a source file, which observes the cancellation of the run
        /// </summary>
        private static async Task<int> RunChunkCreateAsync(IIoService ioService, CancellationTokenSource cancellation)
        {
            using var tempDirectory = new TempDirectory();
            var sourcePath = tempDirectory.GetPath("source.txt");
            await File.WriteAllTextAsync(sourcePath, "Etherna CLI", TestContext.Current.CancellationToken);

            //-i keeps the update check off GitHub
            return await Program.RunAsync(
                ["-i", "chunk", "create", sourcePath, tempDirectory.GetPath("chunks")],
                ioService,
                cancellation);
        }

        /// <summary>
        /// Run the program in its own process, the only way to read the exit code it gives to the shell
        /// </summary>
        private static async Task<int> RunProgramProcessAsync(params string[] args)
        {
            using var process = StartProgramProcess(args);
            await Task.WhenAll(
                process.StandardOutput.ReadToEndAsync(),
                process.StandardError.ReadToEndAsync());
            await process.WaitForExitAsync();

            return process.ExitCode;
        }

        /// <summary>
        /// Start the program in its own process, with its output and its errors redirected. It is started from its
        /// app host, which the build copies beside the tests: the process of the tests is their own executable, not
        /// the dotnet host
        /// </summary>
        private static Process StartProgramProcess(params string[] args)
        {
            var startInfo = new ProcessStartInfo(
                Path.ChangeExtension(typeof(Program).Assembly.Location, OperatingSystem.IsWindows() ? ".exe" : null))
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            foreach (var arg in args)
                startInfo.ArgumentList.Add(arg);

            return Process.Start(startInfo) ?? throw new InvalidOperationException("The program didn't start");
        }
    }
}
