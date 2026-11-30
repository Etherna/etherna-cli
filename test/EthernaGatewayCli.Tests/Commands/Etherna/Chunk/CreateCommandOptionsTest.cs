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
    public class CreateCommandOptionsTest
    {
        // Fields.
        private readonly Mock<IIoService> ioServiceMock = new();

        // Tests.
        [Fact]
        public void ParseArgs_SetsTheIndexFilename()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs(["--index-filename", "index.html"], ioServiceMock.Object);

            // Assert.
            Assert.Equal("index.html", options.IndexFilename.Value);
        }

        [Fact]
        public void ParseArgs_StartsFromTheDefaults()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Action.
            options.ParseArgs([], ioServiceMock.Object);

            // Assert.
            Assert.Null(options.IndexFilename.Value);
        }

        [Fact]
        public void ParseArgs_ThrowsWithoutTheIndexFilename()
        {
            // Setup.
            var options = new CreateCommandOptions();

            // Assert.
            Assert.Throws<ArgumentException>(() => options.ParseArgs(["--index-filename"], ioServiceMock.Object));
        }
    }
}
