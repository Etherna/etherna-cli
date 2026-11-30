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
using System.IO;

namespace Etherna.GatewayCli
{
    /// <summary>
    /// A stream that gives its first bytes, then fails as a response the gateway stops sending
    /// </summary>
    internal sealed class InterruptedStream(byte[] firstBytes) : Stream
    {
        // Fields.
        private bool firstBytesRead;

        // Properties.
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        // Methods.
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (firstBytesRead)
                throw new IOException("The response ended prematurely");

            firstBytesRead = true;
            firstBytes.CopyTo(buffer, offset);
            return firstBytes.Length;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
