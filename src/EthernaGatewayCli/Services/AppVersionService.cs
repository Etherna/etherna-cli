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
using Etherna.GatewayCli.Models.GitHubDto;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Services
{
    internal sealed class AppVersionService(
        IHttpClientFactory httpClientFactory,
        IIoService ioService)
        : IAppVersionService
    {
        // Properties.
        [SuppressMessage("Design", "CA1065:Do not raise exceptions in unexpected locations")]
        public Version CurrentVersion => field ??= new Version(
            Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ??
            throw new InvalidOperationException("Invalid assembly version"));

        // Methods.
        public async Task<bool> CheckNewVersionAsync()
        {
            // Get current version.
            ioService.WriteLine($"Etherna Gateway CLI (v{CurrentVersion})");
            ioService.WriteLine();

            // Get last version form github releases.
            try
            {
                using var httpClient = httpClientFactory.CreateClient();
                httpClient.DefaultRequestHeaders.Add("User-Agent", "EthernaImportClient");
                var gitUrl = "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases";
                var response = await httpClient.GetAsync(gitUrl);
                response.EnsureSuccessStatusCode();
                var gitReleaseVersionsDto = await response.Content.ReadFromJsonAsync<List<GitReleaseVersionDto>>();

                if (gitReleaseVersionsDto is null)
                    return false;

                //only the published stable releases, whose tag is a version
                var lastVersion = gitReleaseVersionsDto
                    .Where(git => git is { Draft: false, Prerelease: false })
                    .Select(git => new
                    {
                        Version = Version.TryParse(git.Tag_name.TrimStart('v', 'V'), out var version) ? version : null,
                        Url = git.Html_url
                    })
                    .Where(v => v.Version is not null)
                    .OrderByDescending(v => v.Version)
                    .FirstOrDefault();

                if (lastVersion is null)
                    return false;

                if (lastVersion.Version > CurrentVersion)
                {
                    ioService.WriteLine(
                        $"""
                         A new release is available: {lastVersion.Version}
                         Upgrade now, or check out the release page at:
                           {lastVersion.Url}
                         """);
                    return true;
                }

                return false;
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                ioService.WriteErrorLine(
                    $"""
                     Unable to check last version on GitHub
                     Error: {ex.Message}
                     """);
                return false;
            }
        }
    }
}