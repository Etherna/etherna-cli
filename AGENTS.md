# Etherna CLI

Etherna CLI is a **.NET console application** (assembly name **`etherna`**, not a library) to interact with the Etherna services. Today its commands are the ones of the Etherna Gateway: `chunk` (create swarm chunks locally, upload chunks from a directory), `download` (download a resource from Swarm), `postage` (create/inspect postage batches), `resource` (pin/unpin Swarm resources, fund/defund their download traffic, list them), `upload` (upload files and directories to Swarm, buying postage batches as needed). It authenticates users against the Etherna SSO server through the EthernaSdk clients.

## Build, run, test

Target framework is **.NET 10** with `TreatWarningsAsErrors=true` and `AnalysisMode=AllEnabledByDefault` (and `Nullable=enable`, `EnableNETAnalyzers=true`) — warnings break the build. `InvariantGlobalization=true` is set on the executable.

```bash
dotnet restore EthernaCli.sln
dotnet build EthernaCli.sln -c Release
dotnet test  EthernaCli.sln -c Release                             # runs the xUnit test project
dotnet run --project src/EthernaCli -- --help                      # root help text
dotnet run --project src/EthernaCli -- postage create -d 20 -t 365 # example command
dotnet publish src/EthernaCli -c Release -r linux-x64              # the native executable, in bin/Release/net10.0/linux-x64/publish
```

`dotnet build` (warnings-as-errors) and `dotnet test` are the verification steps. The tests are in `test/EthernaCli.Tests`, which mirrors the `src/EthernaCli` folder layout: a change of the code comes with its tests, following the testing conventions below. A red test is an open bug tracked on Jira (see **Open bugs** in the testing conventions), not a broken build.

The program is published with **Native AOT** (`PublishAot=true`): the publish gives one native executable, which runs with no .NET runtime installed, and nothing else (`CopyOutputSymbolsToPublishDirectory=false` keeps its debug symbols in the build output). It needs the Native AOT prerequisites of the platform (`clang` on linux, the C++ build tools of Visual Studio on Windows, Xcode on macOS), and compiles only for the operating system it runs on. `PublishAot` also turns on the trim and AOT analyzers at every build, so the code of the program must be AOT safe, and an `IL2026` or `IL3050` breaks the build: no json conversion by reflection, which the native executable disables, but a source generated `JsonSerializerContext` for each type converted (`GitHubJsonSerializerContext`, `PostageBatchJsonSerializerContext`). The project takes a `FrameworkReference` to `Microsoft.AspNetCore.App` (needed by the SDK's native "code" auth flow, which listens for the browser redirect with Kestrel): it is compiled into the executable too, and the project leaves out of the publish the IIS module its runtime pack carries on Windows (`aspnetcorev2_inprocess.dll`), as the web SDK does. `Microsoft.Extensions.Caching.Hybrid`, asked by Duende.AccessTokenManagement, raises trim warnings the program can't solve, on a json serializer that the sign in never reaches: the project exempts that assembly alone, and silences `IL2026` for the native compiler only, so the analyzers of the build keep raising it on the code of the program.

The **`Debug-DevEnv`** build configuration defines the `DEVENV` constant, which switches the `#if DEVENV` blocks in `Program.cs` to local dev services: SSO on `https://localhost:44379/`, gateway on `http://localhost:1633/`. Plain `Debug`/`Release` builds target the production Etherna endpoints from `EthernaUserClientsBuilder` defaults.

`nuget.config` adds the `ethernaNuget` feed (https://nuget.etherna.io/v3/index.json, Etherna's own NuGet server) next to nuget.org — prerelease dependencies like `Etherna.CliHelper` and `Etherna.Sdk.Users.Gateway` come from there. Versioning is automatic via **GitVersion** (`GitVersion.MsBuild`, plus SourceLink). CI (`.github/workflows/publish-stable.yml`), on pull requests and on the tags `v*.*.*`: `build` publishes the native executable for 8 runtime identifiers (linux x64/arm/arm64, macOS x64/arm64, windows x86/x64/arm64) and packs each one alone, a `.zip` on windows and a `.tar.gz` elsewhere; `run` runs each package with `--help` and a `chunk create`, a linux one in a container of an old distribution, emulated by QEMU on arm (`almalinux:8` for x64 and arm64, `ubuntu:22.04` for arm: the oldest images carrying OpenSSL, which `chunk create` loads for its random numbers, asked by BouncyCastle when SwarmSdk derives a key to build the hashing of the chunks), the others on runners whose label names no version, but macOS x64, which none of them runs for free (`macos-26-intel`, to update when GitHub retires it); on a tag only, `release` attaches the 8 packages to the GitHub release, once every build and every run succeeded. The linux executables are linked in the cross build images of .NET (`mcr.microsoft.com/dotnet-buildtools/prereqs:azurelinux-3.0-net10.0-cross-<arch>`), against the root file system they carry (`-p:SysRoot=/crossrootfs/<arch> -p:LinkerFlavor=lld`), the one .NET 10 itself is built against: they start on the glibc of that system or a newer one (Ubuntu 18.04 for x64 and arm64, Ubuntu 22.04 for arm), not only on the one of the runner. The old system comes from an image in both jobs, never from the runner: GitHub retires a runner labelled with its version once newer ones replace it (`ubuntu-22.04` on 17 April 2027), and the jobs asking for it then fail.

## Architecture

Solution `EthernaCli.sln`: the source project **`src/EthernaCli`** (root namespace `Etherna.Cli`; project folder named `EthernaCli`, assembly `etherna`) and its test project **`test/EthernaCli.Tests`** (xUnit + Moq, same root namespace). Under the root, the namespace mirrors the folder path.

- `Program.cs` — the entry point: `ConfigureServices` registers `AddCoreServices` and the CliHelper command tree, parses the args, and registers the EthernaSdk clients configured by them; `Main` then builds the container and executes the parsed command line.
- `Commands/` — the command tree, organized by domain: `EthernaCommand` (root, with `EthernaCommandOptions` holding the global options) and `Commands/Etherna/` with `ChunkCommand` (+ `Chunk/`), `DownloadCommand`, `PostageCommand` (+ `Postage/`), `ResourceCommand` (+ `Resource/`), `UploadCommand`.
- `Services/` — application services behind interfaces: `AppVersionService` (the running version, and the update check against the releases GitHub lists, read with a plain client of `IHttpClientFactory`), `AuthenticationService` (sign-in via `IEthernaSignInService`, reports the authenticated user), `FileService` (MIME type detection via Mime-Detective), `PostageBatchService` (depth calculation and usable-batch resolution for uploads).
- `Models/GitHubDto/` — the release-check DTO, read by `AppVersionService` through `GitHubJsonSerializerContext`.
- `Properties/AssemblyInfo.cs` — opens the internals to the test project (`InternalsVisibleTo`), and to the assembly of the Moq proxies, which mocks the internal interfaces.

### Key cross-cutting points

- **Commands come from `Etherna.CliHelper`.** Each command is an `internal sealed class` declaring its description with `[CommandDescription("...")]` (and `PrintHelpWithNoArgs = false` there, for a command that runs with no args), and overriding `ExecuteAsync(string[] commandArgs, CancellationToken cancellationToken)`. A command with options or arguments declares them with the class it derives from: `CommandWithOptionsBase<TOptions>`, `CommandWithArgumentsBase<TArguments>`, or `CommandBase<TArguments, TOptions>` for both (`CommandBase` for neither). CliHelper sets them from the args, and verifies them, before any command of the path is created, and the command reads them in `ExecuteAsync`, never in its constructor. A command is created when the one before it dispatches to it, so the services of the commands not executed are never built. The command hands the cancellation token to what it awaits (`CA2016` asks for it), and a command overriding the dispatch of its sub commands continues it with `ExecuteSubCommandAsync(commandArgs, cancellationToken)`. The command tree is registered in `Program.cs` via `AddCliHelper<ConsoleIoService>().AddCommand<…>(subCommands => …)` — a new command must be added there, in its domain folder. Help text is generated by CliHelper; there are no manual help strings.
- **Options and arguments are typed properties.** A `<Command>Options` class extends `CommandOptionsBase`, a `<Command>Arguments` class `CommandArgumentsBase`. Every option and every argument is a property holding its definition with `{ get; } = new(...)`, one per line, in the order the help lists them (for the arguments, the order they take the args): `CommandOption` for a flag (`IsFound`), `CommandOption<T>` and `CommandArgument<T>` for a value CliHelper converts to `T` (`Value`, or `Values` for a variadic argument), `CommandEnumOption<TEnum>` for an enum, `CommandConvertedOption<T>` for a conversion of the program. An option is affirmative: it says what the command does, never what it doesn't (`--pin`, not `--no-pin`), so a flag is off by default and the command passes its `IsFound` as it is. The Swarm value types are `IParsable<T>`, so an id is declared with its type (`CommandOption<PostageBatchId>`, `CommandArgument<SwarmReference>`) and never parsed by hand: a value that can't be converted is reported by CliHelper, before any command runs. A path given by the user is a plain `string`, used as it arrives: expanding a leading `~` is the job of the shell, and a quoted `"~/x"` names a directory called `~`, as for every other tool, so CliHelper's `PathResolver` is not used on the args. A value in a unit keeps the unit in its name (`TtlDays`, `AmountPlur`), and the command converts it. `Requirements` reference the properties (`new MinValueOptionRequirement<int>(TtlDays, CommonConsts.MinPostageBatchTtlDays)`), so the compiler checks them. Validation belongs there, not in the command body: a command only checks by hand that it receives no args when it declares no arguments. The TTL of a new postage batch (`--ttl` of `postage create`, `upload` and `chunk upload`) is 2 days at least, `CommonConsts.MinPostageBatchTtlDays`: the amount pays the TTL at the current price with no margin, and one day is exactly the minimum of the postage contract, which Bee refuses.
- **Etherna clients come from the EthernaSdk builders.** `AddEthernaUserClients` registers both authentication flows together; `AuthenticationService` chooses the flow at sign-in time through `AuthenticationServiceOptions`: without an api key the "code" grant flow opens a browser login (local redirect on port 11430), with it the api-key flow is used. The browser login runs as the client `CommonConsts.EthernaCliClientId`, a native app the SSO server keeps on its db and not in its code: it is defined from the developer editor of the SSO, where its redirect (`http://127.0.0.1:11430`) and its scopes are changed, and a local SSO needs a client with the same id for a `Debug-DevEnv` build to sign in. The api key is the arg of `-k/--api-key`, or the content of the file named by `--api-key-file`, which keeps it out of the command line: the two options are mutually exclusive. The file is read at sign-in time, so only by a command that signs in, and its content is trimmed; a path that is not an existing file is reported as a mistake in the args. Then `AddEthernaGatewayClient` registers `IGatewayService`, with `apiCompatibility` driven by `--bee` (Bee vs Beehive API), `dryMode` by `--dry` and `gatewayBaseUrl` by `--gateway-url`, which its option accepts only as an absolute http or https url.
- **The args are parsed once, before the service provider is built.** Some registrations need the options of `etherna`: the api key, or its file, handed to `AuthenticationServiceOptions`, and the compatibility, dry mode and base url of `AddEthernaGatewayClient`. `Program.ConfigureServices` parses the whole command line with CliHelper's `Parse<EthernaCommand>(args)`, which creates no command, reads those options with `GetOptions<EthernaCommandOptions>()`, and registers the clients with them; `Main` builds the container and executes the parsed command line with `ICommandManager.ExecuteAsync`. The options of `etherna` are so effective wherever CliHelper accepts them, after the first command too (`etherna upload --gateway-url <url> --bee SOURCE`). A mistake in the args throws from the parse, before any service is built, and is reported once. A help request configures the services with the options found before it, and executes nothing. A new option that configures a service is read there, from the parsed command line.
- **`--dry` runs a command without writing on the gateway.** The option is the dry mode of the SDK client (`ISwarmClient.IsDryMode`), and it is the SDK that skips the writes: the purchase of a postage batch, the uploads, the pins and the traffic fundings, with their removals. It answers each of them with the zero value of what it returns, like the zero batch id and the zero reference, and the command goes on as when the write succeeds. The reads still reach the gateway, and the sign-in is the real one. `EthernaCommand` writes `Dry Run` before the sub command. A command reads the dry mode from the client only where the zero value is also the answer of a failure: the `false` of `resource pin` (the resource not found) and of `resource defund` (the traffic not funded). A new write goes through `IGatewayService`, or checks the dry mode itself.
- **Authentication is explicit per command.** A command requiring an authenticated user calls `await authService.SignInAsync()` at the start of its `ExecuteAsync`. What the gateway serves to anonymous users is read without a sign-in: `postage info` never signs in, `download` skips it with `-a/--anon`.
- **All console I/O goes through `IIoService`** (CliHelper's `ConsoleIoService`; commands use the inherited `IoService` property) — never `Console` directly.
- **Time comes from the injected `TimeProvider`.** A command that waits or reads the clock receives a `TimeProvider`, which is `TimeProvider.System` in the program: the retries of `upload` and `chunk upload` wait with `Task.Delay(delay, timeProvider)`, and the progress of `chunk upload` reads `GetUtcNow()`. Never a plain `Task.Delay` or `DateTime.UtcNow`, which a test can only wait for.
- **Swarm value types come from the SwarmSdk libraries** (`BzzValue`, `PostageBatchId`, `SwarmHash`, `RedundancyLevel`, …); chunking comes from SwarmSdk's `IChunkService`, registered in `AddCoreServices`.
- **Uploads retry, then fail.** `upload` and `chunk upload` retry a failed upload up to 10 times in a row, 5 seconds apart. When the attempts are exhausted the command throws, and `upload` doesn't go on with the following sources; a traffic funding (`-f/--fund-traffic`) that fails stops it the same way. A failed upload never ends as a completed command.
- **`upload` pins and funds only when asked.** Without options it only uploads. `--pin` asks the pin with the upload itself (`pin: true`, the `Swarm-Pin` header of the request); `-f/--fund-traffic` funds the download traffic of the resource after it. Neither is a default.
- **A mistake in the args is reported by its message.** `Program.Main` writes an `ArgumentException`, which is what CliHelper and the commands throw for args that are not valid, with `WriteErrorLine(e.Message)`. The messages of CliHelper start with the path of the commands (`etherna upload: '--x' is not a valid option.`). Any other exception is written in full, with its stack trace, with `WriteErrorLine` too. `ConsoleIoService` writes the errors on the standard error: the standard output carries only the data.
- **The exit code tells the outcome.** `Program.Main` returns 0 when the command completes or the help is printed, and 1 when the args are not valid or the command throws: a command reports its failure by throwing, never by a printed error alone.
- **`download` saves one file.** It reads the resource with `IGatewayService.GetFileAsync` and saves it in the `-o/--output` directory under the name the resource declares, or the last segment of its address (never with a directory of that name), or in the output path itself when that is not an existing directory. It never overwrites a file, and deletes the one saved in part by a download that fails. With `-a/--anon` it skips the sign-in: the request then leaves without a token, and it is the gateway that decides.
- **The resource commands do one operation each.** There are two pairs of operations, never mixed in a command and never named after each other (no "fund the pinning"): `resource pin` (`CreatePinAsync`, which throws when the gateway doesn't find the resource) and `resource unpin` (`DeletePinAsync`); `resource fund` (`FundResourceDownloadAsync`) and `resource defund` (`DefundResourceDownloadAsync`) for the download traffic. A failure of the gateway goes on as its exception. The two removals are idempotent: a pin of the user the node doesn't find (404) and a traffic funding the user doesn't have (false) are nothing to remove, not a failure. `resource list` prints the pinned references (`GetAllPinsAsync`) and the resources with funded traffic, which only the Etherna Gateway keeps (read from `IEthernaUserGatewayClient` as long as `IGatewayService` doesn't expose them, and skipped with `--bee`).
- **Update check before every command, unless ignored.** `EthernaCommand.RunAsync` writes the running version, then compares it against the latest GitHub release via `IAppVersionService.CheckNewVersionAsync`; when a newer version exists, execution stops. `-i/--ignore-update` skips the check: no request goes to GitHub. Only the published stable releases count: drafts, prereleases and the tags that are not a version are skipped. The check waits for GitHub 10 seconds at most, on the injected `TimeProvider`, and a request GitHub refuses or doesn't answer in time is reported as a failed check, which never stops a command.
- **No `ConfigureAwait(false)`** — this is an application, and `CA2007` is disabled in `.editorconfig`. (This is the opposite of the Etherna SDK/library repos.)

## Issue tracker

Bugs and features are tracked in Jira project **ECLI** (https://etherna.atlassian.net/projects/ECLI). Branch names follow `feature/ECLI-<id>-<slug>` / `improve/ECLI-<id>-<slug>` / `fix/ECLI-<id>-<slug>` — match this when creating branches. `dev` is the integration branch, `main` is stable; stable releases are tagged `v<version>` (which triggers the publish workflow).

# Coding Style

## General Principles

- Keep commits clean: only include changes strictly necessary for the task at hand.
- A security fix keeps its commit message and PR title neutral: the Jira key and what changes, never the vulnerability. The write-up stays in the Jira work item, hidden until the fixed version is released; outside reporters are directed to [SECURITY.md](SECURITY.md).
- Keep `README.md` aligned: when a change touches commands, options, run steps or the release packages, update `README.md` in the same change (it embeds the `etherna --help` output, which `ProgramTest` compares with the program).
- Never reference AI agents or assistants in commits or code — no agent names, no `Co-Authored-By` agent trailers, no "generated/assisted by" notes. Commit messages and code must read as the team's own work.
- Exceptions to these conventions are accepted when strictly necessary or when they significantly improve code quality. Justify with a comment where needed.
- All elements (usings, properties, methods, fields, enum members, etc.) are always alphabetically ordered within their respective sections.
- Prefer primary constructors whenever possible — not limited to DI services. A parameter needing a light transformation still qualifies: capture it and derive a field. Fall back to a classic constructor only when the body needs real logic that can't be expressed as a field initializer.
- Keep code clean: remove unused variables, dead code, and redundant imports.
- Don't extract a private helper method for logic used in a single place — inline it. Reserve helpers for code shared by two or more call sites (or when extraction materially clarifies an otherwise long, complex method).
- Every source file starts with the standard AGPL-3.0 copyright header (`// Copyright 2024-present Etherna SA` … see any existing file).

## Naming

- **Classes/Structs**: PascalCase (`CreateCommand`, `FundCommand`, `InfoCommand`)
- **Interfaces**: `I` prefix (`IAuthenticationService`, `IPostageBatchService`)
- **Async methods**: always `Async` suffix (`RunAsync`, `ExecuteAsync`, `SignInAsync`)
- **Properties**: PascalCase (`Depth`, `IgnoreUpdate`, `UseBeeApi`)
- **Private fields**: `_camelCase` only when backing a same-named property; otherwise plain `camelCase`
- **Primary constructor parameters**: `camelCase` without underscore
- **Constants**: PascalCase (`EthernaCliClientId`, `HttpClientName`)
- **Enums**: PascalCase type and members
- **Namespaces**: `Etherna.Cli.<Feature>` mirroring the folder under the root namespace (e.g. `Etherna.Cli.Commands.Etherna.Postage`)
- **Commands**: `<Action>Command` pattern
- **Options and arguments classes**: `<Command>Options` and `<Command>Arguments` suffix (`CreateCommandOptions`, `UploadCommandArguments`); arguments shared by more commands are named after what they hold (`ResourceRefArguments`)
- **DTOs**: `Dto` suffix (`GitReleaseVersionDto`)

## Code Organization

- One class per file, filename matches class name
- Namespace mirrors folder structure exactly (under the `Etherna.Cli` root namespace)
- Block-scoped namespaces: `namespace X { ... }` — NOT file-scoped
- Using directives at the top of the file, before the namespace block, always alphabetically ordered and kept to the minimum necessary
- No global usings — each file declares its own imports
- Commands organized by domain: `Commands/Etherna/Chunk/`, `Commands/Etherna/Postage/`, `Commands/Etherna/Resource/`

## Comments

Principal comments (generally multiline, important):
```csharp
// Capital start, ending period.
// Continued on next line if needed.
```

Secondary/separator comments:
```csharp
//no space, no capital, no ending period
```

Comment only what helps a future reader: non-obvious behavior, intent, or a gotcha. Do **not** write narration of your own reasoning or decisions — that belongs in the commit message / PR description, never in committed code. If the code and section comments already make the intent clear, add nothing.

XML doc comments (`///`) document the API where they aid understanding; they are not compiler-enforced.

## Member Ordering Within a Class

Use principal-style section comments to delimit groups (singular `// Constructor.` when there is only one), in this order:

```csharp
// Consts.
// Fields.
// Constructors.
// Properties.
// Methods.
// Protected methods.
// Helpers.
```

Options and arguments classes use their own sections: `// Options.` or `// Arguments.` (the definitions, in help order and not alphabetical), followed by `// Requirements.`.

## Class Design

- `internal sealed` for command and service implementations:
  ```csharp
  [CommandDescription("Create a new postage batch")]
  internal sealed class CreateCommand(
      IAuthenticationService authService,
      IGatewayService gatewayService)
      : CommandWithOptionsBase<CreateCommandOptions>
  {
  }
  ```
- `sealed` for options and arguments classes, extending `CommandOptionsBase` and `CommandArgumentsBase`
- Command pattern: the description in `[CommandDescription]`, the options and arguments in the generic base class, and an `ExecuteAsync` override
- Primary constructors everywhere the constructor is a simple assignment

## Async Patterns

- Always suffix with `Async`
- `CancellationToken cancellationToken = default` as the optional last parameter (non-nullable, `default` — not `CancellationToken? = null`)
- Return `Task` or `Task<T>`, never `async void`
- **No `ConfigureAwait(false)`** — this is an application, and `CA2007` is disabled in `.editorconfig`

## Null Handling

- Nullable reference types enabled (`<Nullable>enable</Nullable>`)
- `ArgumentNullException.ThrowIfNull(param)` for parameter validation (no redundant name argument)
- `is null` / `is not null` (not `== null`)
- Prefer `null` over `default` wherever the type admits it: optional parameter defaults, late-init member initializers (`= null!`, not `= default!`), returns and assignments. Keep `default` only where `null` can't apply: non-nullable value types (e.g. `CancellationToken cancellationToken = default`) and unconstrained generic type parameters.
- `??` and `??=` operators; throw expressions: `?? throw new InvalidOperationException()`

## Formatting

- Allman braces (opening brace on new line)
- 4-space indentation (2 spaces in `.csproj` files, per `.editorconfig`)
- Expression-bodied members for single expressions
- String interpolation for user output: `IoService.WriteLine($"Batch id: {batchId}")`
- LINQ method chains: one operation per line, aligned
- Blank line between member sections

## C# Language Features

- Pattern matching: `is`, `is not`, type patterns, property patterns
- Prefer a property pattern over a chain of `&&` that combines a type/null check with member accesses: it expresses the condition as a single declarative "shape" the value must match. This applies also to pure boolean member chains on the same value, with no type/null check involved: `field is { IsInitOnly: false, IsLiteral: false }`, not `!field.IsInitOnly && !field.IsLiteral`
- Switch expressions for multi-branch returns
- Primary constructors everywhere applicable
- Collection expressions: `[]`, `[..spread]`
- Prefer collection expressions over constructors to initialize any collection: `[]` not `new()`, `["a", "b"]` not `new List<string> { "a", "b" }`. Use a constructor only when a collection expression can't express the intent (e.g. presizing capacity with `new List<T>(capacity)`).
- Target-typed `new()` when type is clear from context (for non-collection types)
- Tuple deconstruction for multiple return values
- Use the `field` keyword for field-backed properties (e.g. lazy initialization) instead of declaring an explicit backing field: `public T Prop => field ??= Compute();`
- Lock fields: prefer the dedicated `System.Threading.Lock` type (.NET 9+) over a plain `object` — more expressive, and the compiler enforces correct `lock` usage on it.

## LINQ

- Method syntax preferred over query syntax
- Query syntax only for complex join/groupby with multiple `from` clauses
- Fluent chaining, one operation per line for readability

## Dependency Injection

- Constructor injection exclusively, via primary constructors
- Core services registered in `ServiceCollectionExtensions.AddCoreServices` (`AddTransient`), together with `TimeProvider.System` (`AddSingleton`)
- Commands registered by CliHelper's `AddCommand<…>` tree in `Program.cs`
- Etherna service clients registered via the EthernaSdk builder extension methods (`AddEthernaUserClients` + `AddEthernaGatewayClient`) in `Program.ConfigureServices`, with the parsed options of `etherna`

## Testing (xUnit + Moq)

`test/EthernaCli.Tests` mirrors `src/EthernaCli`. The conventions are the ones of the other Etherna repos:

- One `<Class>Test` class for each class under test, in the same namespace and at the same path of the class
- `[Fact]` for basic tests, `[Theory]` with `[InlineData]`/`[MemberData]` for parameterized cases
- Test names as `Member_ExpectedBehaviour`; AAA pattern with section comments: `// Setup.`, `// Action.`, `// Assert.`
- A command is built with `CommandFactory.Create<TCommand>`, from a container holding the services it asks for as CliHelper does, and run with `RunAsync(args)`; an options class is tested through `ParseArgs`, the arguments through the command that holds them
- Moq for the collaborators that reach the outside (`IIoService`, `IGatewayService`, `IAuthenticationService`, `IAppVersionService`, the sign-in clients of Etherna.Authentication), the real services for everything else (`ChunkService`, `FileService`, on the files of a `TempDirectory`)
- A test doesn't wait for the time of a command: the command receives an `InstantTimeProvider`, whose timers fire at once and whose clock moves only with them and with `Advance`, and the test asserts the delays that were asked for (`Delays`)
- Nothing touches the network. Where the answer of a node matters, like what the SDK throws on a 404, or what it answers in dry mode, `FakeNode` puts a real `GatewayService` and a real `SwarmClient` over an `HttpMessageHandler` answering from memory; `AppVersionServiceTest` serves the releases of GitHub the same way, through a mocked `IHttpClientFactory`
- The tests that read or redirect the console are in the `ConsoleCollection`, which runs alone
- The tests run with the json conversion by reflection disabled (`JsonSerializerIsReflectionEnabledByDefault=false` in the test project), as in the native executable: a conversion that would fail there fails in the tests too. A test converts json through the source generated context of the program, or reads it with `JsonDocument`
- **Open bugs.** A test asserts the right behaviour also when the code is still wrong: it is a plain `[Fact]`/`[Theory]` that stays red until the bug is fixed. The failing tests of a run are the open bugs, tracked on Jira and closed before the release. Never skip such a test, and never assert a wrong behaviour to keep it green. The issue names its test, the test code carries no issue key
- `ProgramTest` calls `Program.Main` only with args that end before a command is executed (a help request, args not valid), or with `-i` and a command that fails before any request (`chunk create` of a missing source): there the services are the real ones, and executing a command without `-i` would ask the real GitHub api for the last release. The exit code is read by running the program in its own process. What the args configure in the services is read from the container that `Program.ConfigureServices` fills, without executing anything
