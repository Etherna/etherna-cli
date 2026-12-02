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

namespace Etherna.Cli
{
    internal static class CommonConsts
    {
        public const string EthernaCliClientId = "dev_XQGmPegnaCb56vBYpCb8";
        public const string HttpClientName = "ethernaAuthnHttpClient";

        // A new postage batch pays its TTL at the price read before the purchase, with no margin, and one day
        // pays exactly the minimum of the postage contract (24 hours of blocks), which Bee refuses before
        // sending the transaction. Two days pay twice the minimum.
        public const int MinPostageBatchTtlDays = 2;
    }
}