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

using Etherna.Sdk.Users.Gateway.Clients;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk;
using Moq;
using System;
using System.Net;
using System.Net.Http;

namespace Etherna.GatewayCli
{
    /// <summary>
    /// A node answering every request with the same response, under a real swarm client and a real gateway
    /// service: what the services throw and return is what they do with that answer of a node
    /// </summary>
    internal static class FakeNode
    {
        public static IGatewayService BuildGatewayService(
            SwarmClients apiCompatibility,
            HttpStatusCode statusCode,
            string content) =>
            new GatewayService(
                new Mock<IEthernaUserGatewayClient>().Object,
                BuildSwarmClient(apiCompatibility, statusCode, content));

        public static ISwarmClient BuildSwarmClient(
            SwarmClients apiCompatibility,
            HttpStatusCode statusCode,
            string content,
            bool isDryMode = false)
        {
            var httpClient = new HttpClient(new StubHttpMessageHandler(_ =>
                new HttpResponseMessage(statusCode) { Content = new StringContent(content) }))
            {
                Timeout = TimeSpan.FromMinutes(30) //as the program configures it
            };

            return new SwarmClient(new Uri("http://node.test/"), apiCompatibility, httpClient, isDryMode);
        }
    }
}
