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
using Xunit;

namespace Etherna.GatewayCli.Services
{
    public sealed class FileServiceTest : IDisposable
    {
        // Consts.
        private const string DefaultMimeType = "application/octet-stream";

        // Fields.
        private readonly FileService fileService = new();
        private readonly TempDirectory tempDirectory = new();

        // Dispose.
        public void Dispose() => tempDirectory.Dispose();

        // Tests.
        [Fact]
        public void GetMimeType_FallsBackToTheContentWithAnExtensionNotKnown()
        {
            // Setup.
            var filePath = WritePngFile("image.unknown-extension");

            // Action.
            var result = fileService.GetMimeType(filePath);

            // Assert.
            Assert.Equal("image/png", result);
        }

        [Fact]
        public void GetMimeType_PrefersTheExtensionToTheContent()
        {
            // Setup.
            var filePath = WritePngFile("image.txt");

            // Action.
            var result = fileService.GetMimeType(filePath);

            // Assert.
            Assert.Equal("text/plain", result);
        }

        [Fact]
        public void GetMimeType_ReturnsTheDefaultWhenNothingIsRecognized()
        {
            // Setup.
            var filePath = WriteUnknownFile("data.unknown-extension");

            // Action.
            var result = fileService.GetMimeType(filePath);

            // Assert.
            Assert.Equal(DefaultMimeType, result);
        }

        [Fact]
        public void GetMimeTypeFromContent_RecognizesTheContent()
        {
            // Setup.
            var filePath = WritePngFile("image.txt");

            // Action.
            var result = fileService.GetMimeTypeFromContent(filePath);

            // Assert.
            Assert.Equal("image/png", result);
        }

        [Fact]
        public void GetMimeTypeFromContent_ReturnsTheDefaultWithAContentNotKnown()
        {
            // Setup.
            var filePath = WriteUnknownFile("data.png");

            // Action.
            var result = fileService.GetMimeTypeFromContent(filePath);

            // Assert.
            Assert.Equal(DefaultMimeType, result);
        }

        [Theory]
        [InlineData("page.html", "text/html")]
        [InlineData("style.css", "text/css")]
        [InlineData("data.json", "application/json")]
        [InlineData("notes.txt", "text/plain")]
        [InlineData("image.PNG", "image/png")]
        [InlineData("video.mp4", "video/mp4")]
        [InlineData("/some/directory/archive.zip", "application/x-zip-compressed")]
        [InlineData("data.unknown-extension", DefaultMimeType)]
        [InlineData("without-extension", DefaultMimeType)]
        public void GetMimeTypeFromExtension_ReadsTheExtensionOfTheFile(string filePath, string expected)
        {
            // Action.
            var result = fileService.GetMimeTypeFromExtension(filePath);

            // Assert.
            Assert.Equal(expected, result);
        }

        // Helpers.
        private string WritePngFile(string fileName)
        {
            //the smallest png: a transparent pixel
            var filePath = tempDirectory.GetPath(fileName);
            File.WriteAllBytes(filePath, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg=="));
            return filePath;
        }

        private string WriteUnknownFile(string fileName)
        {
            var filePath = tempDirectory.GetPath(fileName);
            File.WriteAllBytes(filePath, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);
            return filePath;
        }
    }
}
