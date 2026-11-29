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
using System.Threading.Tasks;
using Xunit;

namespace Etherna.GatewayCli.Commands.Etherna.Resource
{
    public class ListCommandTest
    {
        // Tests.
        [Fact]
        public void Description_DescribesTheCommand()
        {
            // Setup.
            var command = CommandFactory.Create<ListCommand>(new Mock<IIoService>().Object);

            // Assert.
            Assert.Equal("List resources", command.Description);
            Assert.Equal("", command.CommandArgsHelpString);
        }

        [Fact]
        public async Task RunAsync_ListsTheResourcesWithoutArgs()
        {
            // Setup.
            var ioServiceMock = new Mock<IIoService>();
            var command = CommandFactory.Create<ListCommand>(ioServiceMock.Object);

            // Action.
            var exception = await Record.ExceptionAsync(() => command.RunAsync([]));

            // Assert.
            //a command without args is executed, it doesn't print its help
            Assert.IsNotType<NotImplementedException>(exception);
            ioServiceMock.Verify(io => io.Write(It.Is<string?>(o => o != null && o.Contains("Usage:"))), Times.Never);
        }
    }
}
