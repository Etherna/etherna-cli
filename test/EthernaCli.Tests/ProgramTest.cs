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

using Etherna.Cli.Services;
using Etherna.SwarmSdk;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        [InlineData("-k", "id.secret", "--bee", "--dry", "--gateway-url", "http://localhost:1633/", "upload", "source")]
        [InlineData("upload", "-k", "id.secret", "--bee", "--dry", "--gateway-url", "http://localhost:1633/", "source")]
        [InlineData("resource", "--bee", "-k", "id.secret", "pin", "--gateway-url", "http://localhost:1633/", "--dry", ResourceRef)]
        public void ConfigureServices_ConfiguresTheClientsWithTheRootOptionsWhereverGiven(params string[] args)
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            Program.ConfigureServices(services, args);

            // Assert.
            using var serviceProvider = services.BuildServiceProvider();
            var swarmClient = serviceProvider.GetRequiredService<ISwarmClient>();
            Assert.Equal(new Uri("http://localhost:1633/"), swarmClient.NodeUrl);
            Assert.Equal(SwarmClients.Bee, swarmClient.ApiCompatibility);
            Assert.True(swarmClient.IsDryMode);
            Assert.Equal("id.secret", serviceProvider.GetRequiredService<AuthenticationServiceOptions>().ApiKey);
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
            var readmeLines = await File.ReadAllLinesAsync(Path.Combine(FindRepositoryPath(), "README.md"));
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
            Assert.StartsWith(
                "System.IO.FileNotFoundException: Source path does not exist",
                error.ToString(),
                StringComparison.Ordinal);
            Assert.Contains("   at ", error.ToString());
            Assert.DoesNotContain("Exception", output.ToString());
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

        // Helpers.
        private static string FindRepositoryPath()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "EthernaCli.sln")))
                directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Can't find the repository");
        }

        /// <summary>
        /// Run the program in its own process, the only way to read the exit code it gives to the shell
        /// </summary>
        private static async Task<int> RunProgramProcessAsync(params string[] args)
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo(Environment.ProcessPath ?? "dotnet")
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            process.StartInfo.ArgumentList.Add(typeof(Program).Assembly.Location);
            foreach (var arg in args)
                process.StartInfo.ArgumentList.Add(arg);

            process.Start();
            await Task.WhenAll(
                process.StandardOutput.ReadToEndAsync(),
                process.StandardError.ReadToEndAsync());
            await process.WaitForExitAsync();

            return process.ExitCode;
        }
    }
}
