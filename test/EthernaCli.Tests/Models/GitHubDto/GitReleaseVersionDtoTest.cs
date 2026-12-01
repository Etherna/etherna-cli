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
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace Etherna.GatewayCli.Models.GitHubDto
{
    public class GitReleaseVersionDtoTest
    {
        // Consts.
        //two releases as the GitHub api lists them, without the fields the dto doesn't read
        private const string ReleasesJson =
            """
            [
              {
                "url": "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/186251530",
                "assets_url": "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/186251530/assets",
                "html_url": "https://github.com/Etherna/etherna-gateway-cli/releases/tag/v0.3.2",
                "id": 186251530,
                "tag_name": "v0.3.2",
                "name": "v0.3.2",
                "draft": false,
                "prerelease": false,
                "created_at": "2024-11-19T16:21:11Z",
                "published_at": "2024-11-19T16:30:02Z"
              },
              {
                "url": "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/170819231",
                "assets_url": "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/170819231/assets",
                "html_url": "https://github.com/Etherna/etherna-gateway-cli/releases/tag/v0.3.1",
                "id": 170819231,
                "tag_name": "v0.3.1",
                "name": "v0.3.1",
                "draft": true,
                "prerelease": true,
                "created_at": "2024-08-20T10:02:45Z",
                "published_at": "2024-08-20T10:11:30Z"
              }
            ]
            """;

        // Tests.
        [Fact]
        public void Deserialize_ReadsTheReleasesOfTheGitHubApi()
        {
            // Action.
            //with the web defaults, as the json extensions of the http client do
            var result = JsonSerializer.Deserialize<List<GitReleaseVersionDto>>(
                ReleasesJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

            // Assert.
            Assert.Equal(2, result.Count);

            Assert.Equal(
                "https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/186251530/assets",
                result[0].Assets_url);
            Assert.Equal(new DateTime(2024, 11, 19, 16, 21, 11, DateTimeKind.Utc), result[0].Created_at.ToUniversalTime());
            Assert.False(result[0].Draft);
            Assert.Equal("https://github.com/Etherna/etherna-gateway-cli/releases/tag/v0.3.2", result[0].Html_url);
            Assert.Equal(186251530, result[0].Id);
            Assert.Equal("v0.3.2", result[0].Name);
            Assert.False(result[0].Prerelease);
            Assert.Equal(new DateTime(2024, 11, 19, 16, 30, 2, DateTimeKind.Utc), result[0].Published_at.ToUniversalTime());
            Assert.Equal("v0.3.2", result[0].Tag_name);
            Assert.Equal("https://api.github.com/repos/Etherna/etherna-gateway-cli/releases/186251530", result[0].Url);

            Assert.True(result[1].Draft);
            Assert.True(result[1].Prerelease);
            Assert.Equal("v0.3.1", result[1].Tag_name);
        }
    }
}
