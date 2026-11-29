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

namespace Etherna.GatewayCli.Commands.Etherna.Postage
{
    public class CreateCommandOptionsTest
    {
        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Theory]
        [InlineData("-a")]
        [InlineData("--amount")]
        public void ParseArgs_SetsTheAmountInPlur(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs([option, "414720000", "-d", "20"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(BzzValue.FromPlurString("414720000"), options.Amount);
            Assert.Null(options.Ttl);
        }

        [Theory]
        [InlineData("-d")]
        [InlineData("--depth")]
        public void ParseArgs_SetsTheDepth(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", option, "20"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(20, options.Depth);
        }

        [Theory]
        [InlineData("-l")]
        [InlineData("--label")]
        public void ParseArgs_SetsTheLabel(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", "-d", "20", option, "my-label"], ioServiceMock.Object);

            // Assert.
            Assert.Equal("my-label", options.Label);
        }

        [Theory]
        [InlineData("-t")]
        [InlineData("--ttl")]
        public void ParseArgs_SetsTheTtlInDays(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs([option, "30", "-d", "20"], ioServiceMock.Object);

            // Assert.
            Assert.Equal(TimeSpan.FromDays(30), options.Ttl);
            Assert.Null(options.Amount);
        }

        [Fact]
        public void ParseArgs_StartsWithoutLabel()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", "-d", "20"], ioServiceMock.Object);

            // Assert.
            Assert.Null(options.Label);
        }

        [Theory]
        [InlineData("--amount takes a whole number of PLUR, not 'a-lot'", "-a", "a-lot", "-d", "20")]
        [InlineData("--amount takes a whole number of PLUR, not '1.5'", "-a", "1.5", "-d", "20")]
        [InlineData("--depth takes a whole number, not 'deep'", "-a", "414720000", "-d", "deep")]
        [InlineData("--ttl takes a whole number, not 'one-year'", "-t", "one-year", "-d", "20")]
        public void ParseArgs_ThrowsArgumentExceptionWithAValueNotValid(string expectedMessage, params string[] args)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<ArgumentException>(() => options.ParseArgs(args, ioServiceMock.Object));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Fact]
        public void ParseArgs_ThrowsWithADepthHigherThanTheMaximum()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["-a", "414720000", "-d", "48"], ioServiceMock.Object));
            ioServiceMock.Verify(
                io => io.WriteError(It.Is<string>(e => e.Contains("-d has value in range [17, 47]."))),
                Times.Once);
        }

        [Fact]
        public void ParseArgs_ThrowsWithADepthLowerThanTheMinimum()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["-a", "414720000", "-d", "16"], ioServiceMock.Object));
            ioServiceMock.Verify(
                io => io.WriteError(It.Is<string>(e => e.Contains("-d has value in range [17, 47]."))),
                Times.Once);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-1")]
        public void ParseArgs_ThrowsWithATtlLowerThanOneDay(string ttl)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["-t", ttl, "-d", "20"], ioServiceMock.Object));
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-414720000")]
        public void ParseArgs_ThrowsWithAnAmountNotPositive(string amount)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["-a", amount, "-d", "20"], ioServiceMock.Object));
            ioServiceMock.Verify(io => io.WriteError(It.Is<string>(e => e.Contains("-a has min value 1."))), Times.Once);
        }

        [Fact]
        public void ParseArgs_ThrowsWithBothTheAmountAndTheTtl()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(
                () => options.ParseArgs(["-a", "414720000", "-t", "30", "-d", "20"], ioServiceMock.Object));
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutTheAmountAndTheTtl()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["-d", "20"], ioServiceMock.Object));
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutTheDepth()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["-a", "414720000"], ioServiceMock.Object));
            ioServiceMock.Verify(io => io.WriteError(It.Is<string>(e => e.Contains("--depth is required."))), Times.Once);
        }
    }
}
