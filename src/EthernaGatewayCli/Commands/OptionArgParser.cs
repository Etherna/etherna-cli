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
using System.Globalization;

namespace Etherna.GatewayCli.Commands
{
    /// <summary>
    /// Converts the args of the numeric options. A value that is not valid throws an <see cref="ArgumentException"/>
    /// naming the option and the value, which CliHelper reports as a mistake in the args.
    /// </summary>
    internal static class OptionArgParser
    {
        public static int ParseInt32(string optionName, string arg) =>
            int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new ArgumentException($"{optionName} takes a whole number, not '{arg}'");

        public static ushort ParseUInt16(string optionName, string arg) =>
            ushort.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new ArgumentException(
                    $"{optionName} takes a whole number from 0 to {ushort.MaxValue}, not '{arg}'");
    }
}
