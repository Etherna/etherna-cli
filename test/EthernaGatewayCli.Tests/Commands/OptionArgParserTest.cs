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

using System;
using Xunit;

namespace Etherna.GatewayCli.Commands
{
    public class OptionArgParserTest
    {
        // Tests.
        [Theory]
        [InlineData("0", 0)]
        [InlineData("365", 365)]
        [InlineData("-7", -7)]
        public void ParseInt32_ReturnsTheNumber(string arg, int expected)
        {
            // Action.
            var result = OptionArgParser.ParseInt32("--ttl", arg);

            // Assert.
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("one-year")]
        [InlineData("1.5")]
        [InlineData("1,5")]
        [InlineData("")]
        [InlineData("99999999999")]
        public void ParseInt32_ThrowsNamingTheOptionAndTheValue(string arg)
        {
            // Assert.
            var exception = Assert.Throws<ArgumentException>(() => OptionArgParser.ParseInt32("--ttl", arg));
            Assert.Equal($"--ttl takes a whole number, not '{arg}'", exception.Message);
        }

        [Theory]
        [InlineData("0", 0)]
        [InlineData("65535", 65535)]
        public void ParseUInt16_ReturnsTheNumber(string arg, ushort expected)
        {
            // Action.
            var result = OptionArgParser.ParseUInt16("--compact-level", arg);

            // Assert.
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("many")]
        [InlineData("-1")]
        [InlineData("65536")]
        [InlineData("2.5")]
        public void ParseUInt16_ThrowsNamingTheOptionAndTheValue(string arg)
        {
            // Assert.
            var exception = Assert.Throws<ArgumentException>(
                () => OptionArgParser.ParseUInt16("--compact-level", arg));
            Assert.Equal($"--compact-level takes a whole number from 0 to 65535, not '{arg}'", exception.Message);
        }
    }
}
