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
  -k, --api-key string         Api Key (optional)
      --api-key-file string    Read the Api Key from a file
      --bee                    Use bee API
      --dry                    Run in dry mode. Any action on swarm gateway is performed read-only
      --gateway-url string     Custom gateway url
  -i, --ignore-update          Ignore new versions of Etherna CLI

Option requirements:
  --api-key, --api-key-file are mutual exclusive.

Program distributed under AGPLv3 license. Copyright since 2024 by Etherna SA.
You can find source code at: https://github.com/Etherna/etherna-cli

Run 'etherna -h' or 'etherna --help' to print help.
Run 'etherna COMMAND -h' or 'etherna COMMAND --help' for more information on a command.
```

## Issue reports
If you've discovered a bug, or have an idea for a new feature, please report it to our issue manager based on Jira https://etherna.atlassian.net/projects/ECLI.

For a security problem, don't open a public issue: follow [SECURITY.md](SECURITY.md) to report it privately.

## Questions? Problems?

For questions or problems please write an email to [info@etherna.io](mailto:info@etherna.io).

## License

![AGPL Logo](https://www.gnu.org/graphics/agplv3-with-text-162x68.png)

We use the GNU Affero General Public License v3 (AGPL-3.0) for this project.
If you require a custom license, you can contact us at [license@etherna.io](mailto:license@etherna.io).
