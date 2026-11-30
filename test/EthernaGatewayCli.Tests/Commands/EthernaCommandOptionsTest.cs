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

using Etherna.CliHelper.Services;
using Moq;
using System;
using Xunit;

namespace Etherna.GatewayCli.Commands
{
    public class EthernaCommandOptionsTest
    {
        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Theory]
        [InlineData("-ik", "my-key")]
        [InlineData("-ikmy-key")]
        public void ParseArgs_AcceptsTheShortOptionsComposed(params string[] args)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            options.ParseArgs(args, ioServiceMock.Object);

            // Assert.
            Assert.Equal("my-key", options.ApiKey);
            Assert.True(options.IgnoreUpdate);
        }

        [Fact]
        public void ParseArgs_ReadsOnlyTheOptionsBeforeTheFirstCommand()
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            var result = options.ParseArgs(["-i", "upload", "-k", "my-key", "--bee"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(1, result);
            Assert.True(options.IgnoreUpdate);
            Assert.Null(options.ApiKey);
            Assert.False(options.UseBeeApi);
        }

        [Theory]
        [InlineData("-k")]
        [InlineData("--api-key")]
        public void ParseArgs_SetsTheApiKey(string option)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            var result = options.ParseArgs([option, "my-key"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(2, result);
            Assert.Equal("my-key", options.ApiKey);
        }

        [Fact]
        public void ParseArgs_SetsTheBeeApi()
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            options.ParseArgs(["--bee"], ioServiceMock.Object);

            // Assert.
            Assert.True(options.UseBeeApi);
        }

        [Theory]
        [InlineData("http://localhost:1633/")]
        [InlineData("https://gateway.etherna.io/")]
        public void ParseArgs_SetsTheCustomGatewayUrl(string gatewayUrl)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            options.ParseArgs(["--gateway-url", gatewayUrl], ioServiceMock.Object);

            // Assert.
            Assert.Equal(gatewayUrl, options.CustomGatewayUrl);
        }

        [Theory]
        [InlineData("-i")]
        [InlineData("--ignore-update")]
        public void ParseArgs_SetsTheIgnoreUpdate(string option)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.True(options.IgnoreUpdate);
        }

        [Fact]
        public void ParseArgs_StartsFromTheDefaults()
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Action.
            var result = options.ParseArgs([], ioServiceMock.Object);

            // Assert.
            Assert.Equal(0, result);
            Assert.Null(options.ApiKey);
            Assert.Null(options.CustomGatewayUrl);
            Assert.False(options.IgnoreUpdate);
            Assert.False(options.UseBeeApi);
        }

        [Theory]
        [InlineData("-k")]
        [InlineData("--api-key")]
        [InlineData("--gateway-url")]
        public void ParseArgs_ThrowsWhenAnOptionHasNoValue(string option)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs([option], ioServiceMock.Object));
        }

        [Theory]
        [InlineData("not a url")]
        [InlineData("localhost:1633")]
        [InlineData("/gateway/path")]
        [InlineData("ftp://gateway.etherna.io/")]
        public void ParseArgs_ThrowsWithAGatewayUrlNotValid(string gatewayUrl)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Assert.
            var exception = Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["--gateway-url", gatewayUrl], ioServiceMock.Object));
            Assert.Equal(
                $"--gateway-url takes an absolute http or https url, not '{gatewayUrl}'",
                exception.Message);
            Assert.Null(options.CustomGatewayUrl);
        }

        [Theory]
        [InlineData("-x")]
        [InlineData("--unknown")]
        [InlineData("-i", "-i")]
        public void ParseArgs_ThrowsWithAnOptionNotValid(params string[] args)
        {
            // Setup.
            var options = new EthernaCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioServiceMock.Object));
        }
    }
}
