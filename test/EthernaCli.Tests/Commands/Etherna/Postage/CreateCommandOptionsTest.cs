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

using Etherna.CliHelper.Commands;
using Etherna.SwarmSdk.Models;
using System;
using Xunit;

namespace Etherna.Cli.Commands.Etherna.Postage
{
    public class CreateCommandOptionsTest
    {
        // Tests.
        [Theory]
        [InlineData("-a")]
        [InlineData("--amount")]
        public void ParseArgs_SetsTheAmountInPlur(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs([option, "414720000", "-d", "20"]);

            // Assert.
            Assert.Equal(414720000, options.AmountPlur.Value);
            Assert.False(options.TtlDays.IsFound);
        }

        [Theory]
        [InlineData("-d")]
        [InlineData("--depth")]
        public void ParseArgs_SetsTheDepth(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", option, "20"]);

            // Assert.
            Assert.Equal(20, options.Depth.Value);
        }

        [Theory]
        [InlineData("-l")]
        [InlineData("--label")]
        public void ParseArgs_SetsTheLabel(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", "-d", "20", option, "my-label"]);

            // Assert.
            Assert.Equal("my-label", options.Label.Value);
        }

        [Theory]
        [InlineData("-t")]
        [InlineData("--ttl")]
        public void ParseArgs_SetsTheTtlInDays(string option)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs([option, "30", "-d", "20"]);

            // Assert.
            Assert.Equal(30, options.TtlDays.Value);
            Assert.False(options.AmountPlur.IsFound);
        }

        [Fact]
        public void ParseArgs_StartsWithoutLabel()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["-a", "414720000", "-d", "20"]);

            // Assert.
            Assert.Null(options.Label.Value);
        }

        [Theory]
        [InlineData("'a-lot' is not valid for -a plur.", "-a", "a-lot", "-d", "20")]
        [InlineData("'1.5' is not valid for -a plur.", "-a", "1.5", "-d", "20")]
        [InlineData("'deep' is not valid for -d number.", "-a", "414720000", "-d", "deep")]
        [InlineData("'one-year' is not valid for -t days.", "-t", "one-year", "-d", "20")]
        public void ParseArgs_ThrowsCommandLineExceptionWithAValueNotValid(string expectedMessage, params string[] args)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(args));
            Assert.Equal(expectedMessage, exception.Message);
        }

        [Fact]
        public void ParseArgs_ThrowsWithADepthHigherThanTheMaximum()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(
                () => options.ParseArgs(["-a", "414720000", "-d", "48"]));
            Assert.Contains("-d has value in range [17, 47].", exception.Message);
        }

        [Fact]
        public void ParseArgs_ThrowsWithADepthLowerThanTheMinimum()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(
                () => options.ParseArgs(["-a", "414720000", "-d", "16"]));
            Assert.Contains("-d has value in range [17, 47].", exception.Message);
        }

        [Theory]
        [InlineData("1")]
        [InlineData("0")]
        [InlineData("-1")]
        public void ParseArgs_ThrowsWithATtlLowerThanTwoDays(string ttl)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(["-t", ttl, "-d", "20"]));
            Assert.Contains("-t has min value 2.", exception.Message);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-414720000")]
        public void ParseArgs_ThrowsWithAnAmountNotPositive(string amount)
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(
                () => options.ParseArgs(["-a", amount, "-d", "20"]));
            Assert.Contains("-a has min value 1.", exception.Message);
        }

        [Fact]
        public void ParseArgs_ThrowsWithBothTheAmountAndTheTtl()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<CommandLineException>(
                () => options.ParseArgs(["-a", "414720000", "-t", "30", "-d", "20"]));
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutTheAmountAndTheTtl()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<CommandLineException>(() => options.ParseArgs(["-d", "20"]));
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutTheDepth()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            var exception = Assert.Throws<CommandLineException>(() => options.ParseArgs(["-a", "414720000"]));
            Assert.Contains("--depth is required.", exception.Message);
        }
    }
}
