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
using System;

namespace Etherna.GatewayCli.Services
{
    /// <summary>
    /// An io service that reads and writes nothing. The parse of the root options done before the services are
    /// built runs on it: the mistakes in the args are reported once, when the command parses them again
    /// </summary>
    internal sealed class SilentIoService : IIoService
    {
        // Methods.
        public ConsoleKeyInfo ReadKey() => default;

        public string? ReadLine() => null;

        public void Write(string? value) { }

        public void WriteError(string value) { }

        public void WriteErrorLine(string value) { }

        public void WriteLine(string? value = null) { }
    }
}
