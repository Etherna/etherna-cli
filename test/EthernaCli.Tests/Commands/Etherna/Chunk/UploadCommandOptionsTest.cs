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

namespace Etherna.GatewayCli.Commands.Etherna.Chunk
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
            Assert.True(options.NewPostageAutoPurchase.IsFound);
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
            Assert.Equal("my-label", options.NewPostageLabel.Value);
        }

        [Fact]
        public void ParseArgs_SetsThePostageBatchToUse()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs(["--postage", PostageBatchId], ioServiceMock.Object);

            // Assert.
            Assert.Equal(PostageBatchId, options.UsePostageBatchId.Value.ToString());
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
            Assert.Equal(30, options.NewPostageTtlDays.Value);
        }

        [Fact]
        public void ParseArgs_StartsFromTheDefaults()
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Action.
            options.ParseArgs([], ioServiceMock.Object);

            // Assert.
            Assert.False(options.NewPostageAutoPurchase.IsFound);
            Assert.Null(options.NewPostageLabel.Value);
            Assert.Equal(365, options.NewPostageTtlDays.Value);
            Assert.False(options.UsePostageBatchId.IsFound);
        }

        [Theory]
        [InlineData("one-year")]
        [InlineData("1.5")]
        public void ParseArgs_ThrowsArgumentExceptionWithATtlNotValid(string ttl)
        {
            // Setup.
            var options = new UploadCommandOptions();

            // Assert.
            var exception = Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["-t", ttl], ioServiceMock.Object));
            Assert.Equal($"'{ttl}' is not a valid int32 for -t.", exception.Message);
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
