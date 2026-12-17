# Etherna CLI

## Overview

A CLI interface to Etherna services

## Instructions
Download the package of your system from the [release page](https://github.com/Etherna/etherna-cli/releases), and extract the `etherna` executable from it: it is a native executable, which runs with nothing else installed.

### How to use

```
etherna
A CLI interface to Etherna services

Usage:  etherna [OPTIONS] COMMAND

Commands:
  chunk       Manage swarm chunks
  download    Download a resource from Swarm
  login       Log in, keeping the session for the next commands
  logout      Log out, ending the session kept by login
  postage     Manage postage batches
  resource    Manage Swarm resources
  upload      Upload files and directories to Swarm

Options:
  -k, --api-key key          Api Key (optional)
      --api-key-file path    Read the Api Key from a file
      --bee                  Use bee API
      --dry                  Run in dry mode. Any action on swarm gateway is performed read-only
      --gateway-url url      Custom gateway url
  -i, --ignore-update        Ignore new versions of Etherna CLI
  -w, --write-file path      Write each result of upload, chunk create and postage create as a JSON line to a file, or to the standard output with '-'

Option requirements:
  --api-key, --api-key-file are mutual exclusive.

Program distributed under AGPLv3 license. Copyright since 2024 by Etherna SA.
You can find source code at: https://github.com/Etherna/etherna-cli

Run 'etherna -h' or 'etherna --help' to print help.
Run 'etherna COMMAND -h' or 'etherna COMMAND --help' for more information on a command.
```

### Log and results
`etherna` writes its log on the standard error, and leaves the standard output to the data: the help, the
postage batch of `postage info`, the lists of `resource list`, and the results of `etherna -w -`. The log of a
run is kept in a file with `2>`, and the data with `>`:

```
etherna upload my-file.txt 2> upload.log
etherna postage info <batch-id> > batch.json
```

With `-w`/`--write-file`, `upload`, `chunk create` and `postage create` write each result as soon as it
completes, as a line of JSON ([JSON Lines](https://jsonlines.org)): in a file, created or emptied when the run
starts, so a run ending early leaves the results of what it did, or on the standard output with `-`, for a script
to read while the log stays on the terminal:

```
etherna -w results.jsonl upload my-file.txt my-directory
etherna -w - chunk create my-file.txt chunks | jq -r .SwarmReference
```

Every line has the same keys, in the same order, null when they don't apply:

```
{"Outcome":"uploaded","CompletedDateTimeUtc":"2026-12-14T19:26:26.9946118Z","Source":"my-file.txt","SwarmReference":"e87c…","PostageBatchId":"f1e4…","Error":null}
{"Outcome":"created","CompletedDateTimeUtc":"2026-12-14T19:31:02.1173094Z","Source":null,"SwarmReference":null,"PostageBatchId":"f1e4…","Error":null}
```

* `Outcome` is `uploaded` for a source of `upload`, `created` for the chunks of `chunk create` and for the
  postage batch of `postage create`, and `failed`, with the message of the error in `Error`: the run then ends
  with an error.
* `Source` is the file or the directory uploaded or chunked, as the args give it. It is null for a postage batch.
* `SwarmReference` is the reference of the uploaded source, or the root reference of the chunks created. A source
  that was uploaded, and whose traffic funding failed, keeps it in its `failed` line.
* `PostageBatchId` is the postage batch created by `postage create`, or the one stamping the upload. A batch that
  was bought, and that failed to become usable, keeps it in its `failed` line.

A dry run (`--dry`) writes its results too, with the zero reference and the zero postage batch that stand for what
it doesn't write on the gateway.

## Issue reports
If you've discovered a bug, or have an idea for a new feature, please report it to our issue manager based on Jira https://etherna.atlassian.net/projects/ECLI.

For a security problem, don't open a public issue: follow [SECURITY.md](SECURITY.md) to report it privately.

## Questions? Problems?

For questions or problems please write an email to [info@etherna.io](mailto:info@etherna.io).

## License

![AGPL Logo](https://www.gnu.org/graphics/agplv3-with-text-162x68.png)

We use the GNU Affero General Public License v3 (AGPL-3.0) for this project.
If you require a custom license, you can contact us at [license@etherna.io](mailto:license@etherna.io).
