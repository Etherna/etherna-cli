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

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    public class DefundCommandOptionsTest
    {
        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Theory]
        [InlineData("-pt")]
        [InlineData("--pin", "--traffic")]
        public void ParseArgs_SetsBothThePinningAndTheTraffic(params string[] args)
        {
            // Setup.
            var options = new DefundCommandOptions();

            // Action.
            options.ParseArgs(args, ioServiceMock.Object);

            // Assert.
            Assert.True(options.DefundPinning);
            Assert.True(options.DefundTraffic);
        }

        [Theory]
        [InlineData("-p")]
        [InlineData("--pin")]
        public void ParseArgs_SetsThePinning(string option)
        {
            // Setup.
            var options = new DefundCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.True(options.DefundPinning);
            Assert.False(options.DefundTraffic);
        }

        [Theory]
        [InlineData("-t")]
        [InlineData("--traffic")]
        public void ParseArgs_SetsTheTraffic(string option)
        {
            // Setup.
            var options = new DefundCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.False(options.DefundPinning);
            Assert.True(options.DefundTraffic);
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutThePinningAndTheTraffic()
        {
            // Setup.
            var options = new DefundCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs([], ioServiceMock.Object));
            ioServiceMock.Verify(
                io => io.WriteError(It.Is<string>(e => e.Contains("--pin, --traffic at least one is required."))),
                Times.Once);
        }
    }
}
