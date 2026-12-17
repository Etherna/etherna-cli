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

using Etherna.Cli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Services;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Net.Http;
using Xunit;

namespace Etherna.Cli
{
    public class ServiceCollectionExtensionsTest
    {
        // Tests.
        [Fact]
        public async Task AddCoreServices_RegistersTheHttpClientFactory()
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            services.AddCoreServices();

            // Assert.
            await using var serviceProvider = services.BuildServiceProvider();
            Assert.NotNull(serviceProvider.GetService<IHttpClientFactory>());
        }

        [Theory]
        [InlineData(typeof(IAppVersionService), typeof(AppVersionService))]
        [InlineData(typeof(IAuthenticationService), typeof(AuthenticationService))]
        [InlineData(typeof(IChunkService), typeof(ChunkService))]
        [InlineData(typeof(IFileService), typeof(FileService))]
        [InlineData(typeof(IGatewayService), typeof(GatewayService))]
        [InlineData(typeof(IPostageBatchService), typeof(PostageBatchService))]
        [InlineData(typeof(IResultReporterService), typeof(JsonResultReporterService))]
        public void AddCoreServices_RegistersTheTransientServices(Type serviceType, Type implementationType)
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            services.AddCoreServices();

            // Assert.
            var descriptor = Assert.Single(services, d => d.ServiceType == serviceType);
            Assert.Equal(implementationType, descriptor.ImplementationType);
            Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
        }

        [Fact]
        public void AddCoreServices_RegistersOnlyItsServices()
        {
            // Setup.
            var services = new ServiceCollection();

            // Action.
            services.AddCoreServices();

            // Assert.
            //beside what the http client factory registers
            Assert.Equal(7, services.Count(d =>
                d.ImplementationType?.Namespace?.StartsWith("Etherna.", StringComparison.Ordinal) == true));
        }
    }
}
