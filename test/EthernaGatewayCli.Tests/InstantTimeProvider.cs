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

using Moq;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Etherna.GatewayCli
{
    /// <summary>
    /// A time provider whose timers fire at once, moving its clock forward by their due time: a delay asked to it
    /// completes without waiting, and is recorded. Its clock moves only with them, and with <see cref="Advance"/>
    /// </summary>
    internal sealed class InstantTimeProvider : TimeProvider
    {
        // Fields.
        private DateTimeOffset utcNow = DateTimeOffset.UnixEpoch;

        // Properties.
        public List<TimeSpan> Delays { get; } = [];

        // Methods.
        public void Advance(TimeSpan time) => utcNow += time;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Delays.Add(dueTime);
            Advance(dueTime);
            callback(state);

            return Mock.Of<ITimer>();
        }

        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
