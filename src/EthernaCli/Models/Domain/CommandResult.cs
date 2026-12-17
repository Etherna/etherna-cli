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

using Etherna.SwarmSdk.Models;
using System;

namespace Etherna.Cli.Models.Domain
{
    /// <summary>
    /// A result of a command, to report as soon as it completes: what the command produced, or its failure to
    /// produce it
    /// </summary>
    internal sealed class CommandResult
    {
        // Constructor.
        private CommandResult(
            CommandResultOutcome outcome,
            string? source,
            SwarmReference? reference,
            PostageBatchId? postageBatchId,
            Exception? exception)
        {
            Exception = exception;
            Outcome = outcome;
            PostageBatchId = postageBatchId;
            Reference = reference;
            Source = source;
        }

        // Properties.
        /// <summary>
        /// The failure of a failed result
        /// </summary>
        public Exception? Exception { get; }

        public CommandResultOutcome Outcome { get; }

        /// <summary>
        /// The postage batch created, or the one stamping an upload
        /// </summary>
        public PostageBatchId? PostageBatchId { get; }

        /// <summary>
        /// The reference of an uploaded source, or the root reference of the chunks created from a source
        /// </summary>
        public SwarmReference? Reference { get; }

        /// <summary>
        /// The path of the source uploaded or chunked, as the args give it
        /// </summary>
        public string? Source { get; }

        // Methods.
        public static CommandResult ChunksCreated(string source, SwarmReference reference) =>
            new(CommandResultOutcome.Created, source, reference, null, null);

        /// <summary>
        /// The failure of a result, with what the command had of it when it failed
        /// </summary>
        public static CommandResult Failed(
            Exception exception,
            string? source = null,
            SwarmReference? reference = null,
            PostageBatchId? postageBatchId = null) =>
            new(CommandResultOutcome.Failed, source, reference, postageBatchId, exception);

        public static CommandResult PostageBatchCreated(PostageBatchId postageBatchId) =>
            new(CommandResultOutcome.Created, null, null, postageBatchId, null);

        public static CommandResult Uploaded(string source, SwarmReference reference, PostageBatchId postageBatchId) =>
            new(CommandResultOutcome.Uploaded, source, reference, postageBatchId, null);
    }
}
