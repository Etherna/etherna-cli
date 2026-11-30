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

using Etherna.CliHelper.Commands.Models;
using Etherna.GatewayCli.Services;
using Etherna.Sdk.Users.Gateway.Services;
using Etherna.SwarmSdk.Models;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Etherna.GatewayCli.Commands.Etherna
{
    internal sealed class DownloadCommand(
        IAuthenticationService authService,
        IGatewayService gatewayService)
        : CommandBase<DownloadCommandOptions>
    {
        // Properties.
        public override string CommandArgsHelpString => "RESOURCE";
        public override string Description => "Download a resource from Swarm";

        // Protected methods.
        protected override async Task ExecuteAsync(string[] commandArgs)
        {
            ArgumentNullException.ThrowIfNull(commandArgs);

            // Parse args.
            if (commandArgs.Length != 1)
                throw new ArgumentException("Download requires exactly 1 argument");
            if (!SwarmAddress.TryParse(commandArgs[0], CultureInfo.InvariantCulture, out var address))
                throw new ArgumentException($"\"{commandArgs[0]}\" is not a valid Swarm address");

            // Authenticate user.
            if (!Options.RunAnonymously)
                await authService.SignInAsync();

            // Download resource.
            IoService.WriteLine($"Downloading {address}...");
            await using var file = await gatewayService.GetFileAsync(address);

            //the name the resource declares, or the last segment of its address. Never a directory with it
            var contentDisposition = file.Headers.ContentDisposition;
            var fileName = Path.GetFileName((contentDisposition?.FileNameStar ?? contentDisposition?.FileName)?.Trim('"'));
            if (string.IsNullOrEmpty(fileName))
                fileName = address.Path.Split(SwarmAddress.Separator, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ??
                    address.Reference.ToString();

            var outputPath = Directory.Exists(Options.OutputPath)
                ? Path.Combine(Options.OutputPath, fileName)
                : Options.OutputPath;
            if (File.Exists(outputPath))
                throw new InvalidOperationException($"Output file \"{outputPath}\" already exists");

            var outputStream = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write);
            try
            {
                await using (outputStream)
                    await file.Stream.CopyToAsync(outputStream);
            }
            catch
            {
                //a file saved in part would make the next run refuse to overwrite it
                File.Delete(outputPath);
                throw;
            }

            IoService.WriteLine($"Saved to {outputPath}");
        }
    }
}
