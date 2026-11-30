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

namespace Etherna.GatewayCli.Commands.Etherna
{
    public class DownloadCommandOptionsTest
    {
        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Theory]
        [InlineData("-a")]
        [InlineData("--anon")]
        public void ParseArgs_SetsTheAnonymousRun(string option)
        {
            // Setup.
            var options = new DownloadCommandOptions();

            // Action.
            options.ParseArgs([option], ioServiceMock.Object);

            // Assert.
            Assert.True(options.RunAnonymously.IsFound);
        }

        [Theory]
        [InlineData("-o")]
        [InlineData("--output")]
        public void ParseArgs_SetsTheOutputPath(string option)
        {
            // Setup.
            var options = new DownloadCommandOptions();

            // Action.
            options.ParseArgs([option, "/my/output"], ioServiceMock.Object);

            // Assert.
            Assert.Equal("/my/output", options.OutputPath.Value);
        }

        [Fact]
        public void ParseArgs_StartsFromTheDefaults()
        {
            // Setup.
            var options = new DownloadCommandOptions();

            // Action.
            options.ParseArgs([], ioServiceMock.Object);

            // Assert.
            Assert.Equal(Environment.CurrentDirectory, options.OutputPath.Value);
            Assert.False(options.RunAnonymously.IsFound);
        }

        [Theory]
        [InlineData("-o")]
        [InlineData("--output")]
        public void ParseArgs_ThrowsWithoutTheOutputPath(string option)
        {
            // Setup.
            var options = new DownloadCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs([option], ioServiceMock.Object));
        }
    }
}
