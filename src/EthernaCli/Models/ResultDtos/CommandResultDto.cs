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

using Etherna.Cli.Models.Domain;
using System;

namespace Etherna.Cli.Models.ResultDtos
{
    /// <summary>
    /// A line of the results of a run: a result of a command. Every line has the same keys, in the same order, null
    /// when they don't apply, as the lines of the Etherna Video Importer have.
    /// </summary>
    internal sealed class CommandResultDto
    {
        // Consts.
        public const string CreatedOutcome = "created";
        public const string FailedOutcome = "failed";
        public const string UploadedOutcome = "uploaded";

        // Constructor.
        // Not a public one, nor a primary one, which is public: the json source generator would take it to read a
        // line back, and generate the metadata of the exception of the result, which can't be trimmed.
        internal CommandResultDto(
            CommandResult result,
            DateTime completedDateTimeUtc)
        {
            ArgumentNullException.ThrowIfNull(result);

            CompletedDateTimeUtc = completedDateTimeUtc;
            Error = result.Exception?.Message;
            Outcome = result.Outcome switch
            {
                CommandResultOutcome.Created => CreatedOutcome,
                CommandResultOutcome.Failed => FailedOutcome,
                CommandResultOutcome.Uploaded => UploadedOutcome,
                _ => throw new InvalidOperationException()
            };
            PostageBatchId = result.PostageBatchId?.ToString();
            Source = result.Source;
            SwarmReference = result.Reference?.ToString();
        }

        // Properties.
        //in the order of the keys of the line: the serializer writes them in their declaration order
        /// <summary>
        /// The outcome of the result: uploaded, created or failed
        /// </summary>
        public string Outcome { get; }

        public DateTime CompletedDateTimeUtc { get; }

        /// <summary>
        /// The path of the source uploaded or chunked, null on the result of a postage batch
        /// </summary>
        public string? Source { get; }

        /// <summary>
        /// The reference of the uploaded source, or the root reference of the chunks created from it
        /// </summary>
        public string? SwarmReference { get; }

        /// <summary>
        /// The postage batch created, or the one stamping the upload
        /// </summary>
        public string? PostageBatchId { get; }

        /// <summary>
        /// The message of the exception of a failed result
        /// </summary>
        public string? Error { get; }
    }
}
