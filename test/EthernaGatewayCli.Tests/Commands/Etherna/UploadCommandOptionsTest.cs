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
using Etherna.SwarmSdk.Models;
using Moq;
using System;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna
{
    public class UploadCommandOptionsTest
    {
        // Consts.
        private const string PostageBatchId = "f1e4ff753ea1cb923269ed0cda909d13a10d624719edf261e196584e9e764e50";

        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Theory]
        [InlineData("-A")]
        [InlineData("--auto-purchase")]
        public void ParseArgs_SetsTheAutoPurchase(string option)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.True(options.NewPostageAutoPurchase);
        }

        [Theory]
        [InlineData("-c")]
        [InlineData("--compact-level")]
        public void ParseArgs_SetsTheCompactLevel(string option)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option, "100"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(100, options.CompactLevel);
        }

        [Theory]
        [InlineData("-f")]
        [InlineData("--fund-traffic")]
        public void ParseArgs_SetsTheFundingOfTheTraffic(string option)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.True(options.OfferDownload);
        }

        [Theory]
        [InlineData("-l")]
        [InlineData("--label")]
        public void ParseArgs_SetsTheLabelOfTheNewBatch(string option)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option, "my-label"], ioServiceMock.Object);

            // Assert.
            Assert.Equal("my-label", options.NewPostageLabel);
        }

        [Fact]
        public void ParseArgs_SetsTheNoPin()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs(["--no-pin"], ioServiceMock.Object);

            // Assert.
            Assert.False(options.PinResource);
        }

        [Fact]
        public void ParseArgs_SetsThePostageBatchToUse()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs(["--postage", PostageBatchId], ioServiceMock.Object);

            // Assert.
            Assert.Equal(PostageBatchId, options.UsePostageBatchId);
        }

        [Theory]
        [InlineData("-r", "0", RedundancyLevel.None)]
        [InlineData("-r", "1", RedundancyLevel.Medium)]
        [InlineData("-r", "2", RedundancyLevel.Strong)]
        [InlineData("-r", "3", RedundancyLevel.Insane)]
        [InlineData("--redundancy-level", "4", RedundancyLevel.Paranoid)]
        public void ParseArgs_SetsTheRedundancyLevel(string option, string value, RedundancyLevel expected)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option, value], ioServiceMock.Object);

            // Assert.
            Assert.Equal(expected, options.RedundancyLevel);
        }

        [Theory]
        [InlineData("-t")]
        [InlineData("--ttl")]
        public void ParseArgs_SetsTheTtlOfTheNewBatchInDays(string option)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([option, "30"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(TimeSpan.FromDays(30), options.NewPostageTtl);
        }

        [Fact]
        public void ParseArgs_StartsFromTheDefaults()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([], ioServiceMock.Object);

            // Assert.
            Assert.Equal(0, options.CompactLevel);
            Assert.False(options.NewPostageAutoPurchase);
            Assert.Null(options.NewPostageLabel);
            Assert.Equal(TimeSpan.FromDays(365), options.NewPostageTtl);
            Assert.False(options.OfferDownload);
            Assert.True(options.PinResource);
            Assert.Equal(RedundancyLevel.None, options.RedundancyLevel);
            Assert.Null(options.UsePostageBatchId);
        }

        [Theory]
        [InlineData("-c", "many", "--compact-level")]
        [InlineData("-c", "-1", "--compact-level")]
        [InlineData("-c", "65536", "--compact-level")]
        [InlineData("-r", "strong", "--redundancy-level")]
        [InlineData("-t", "one-year", "--ttl")]
        [InlineData("-t", "1.5", "--ttl")]
        public void ParseArgs_ThrowsArgumentExceptionWithAValueNotValid(string option, string value, string optionName)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Assert.
            var exception = Assert.Throws<ArgumentException>(
                () => options.ParseArgs([option, value], ioServiceMock.Object));
            Assert.StartsWith(optionName + " takes a whole number", exception.Message, StringComparison.Ordinal);
            Assert.EndsWith($"not '{value}'", exception.Message, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-1")]
        public void ParseArgs_ThrowsWithATtlLowerThanOneDay(string ttl)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["--ttl", ttl], ioServiceMock.Object));
            ioServiceMock.Verify(io => io.WriteError(It.Is<string>(e => e.Contains("--ttl has min value 1."))), Times.Once);
        }

        [Fact]
        public void ParseArgs_ThrowsWithARedundancyLevelOverParanoid()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["-r", "5"], ioServiceMock.Object));
            ioServiceMock.Verify(io => io.WriteError(It.Is<string>(e => e.Contains("has max value 4"))), Times.Once);
        }

        [Theory]
        [InlineData("--auto-purchase")]
        [InlineData("--label", "my-label")]
        [InlineData("--ttl", "30")]
        public void ParseArgs_ThrowsWithAnOptionOfTheNewBatchAndABatchToUse(params string[] newBatchArgs)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["--postage", PostageBatchId, .. newBatchArgs], ioServiceMock.Object));
        }
    }
}
