# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

RZ.Foundation is a functional programming library for C#, currently built on top of LanguageExt. It provides syntactic sugar for composable error handling (Outcome/ErrorInfo), Option extensions, async helpers, and JSON serialization for functional types. Published as a NuGet package.

**Direction:** the library is being gradually decoupled from LanguageExt. Don't add new public API that requires a LanguageExt type in its signature unless there is no alternative.

The established pattern for retiring such API is **deprecate, then delete** — mark it `[Obsolete]` with a reason so consumers get a migration window, rather than removing it outright. In progress (July 2026):

- `ErrorFrom.Exception(LanguageExt.Common.Error)` — **removed**.
- `Outcome<T>`'s implicit conversion from `LanguageExt.Common.Error` — **`[Obsolete]`**, pending removal. It still compiles only because `Error` converts implicitly to `Exception`, so it now routes through `ErrorFrom.Exception(Exception)`. When you delete it, delete `OutcomeTest.Convert_from_error` with it (that test carries a `#pragma warning disable CS0618` for exactly this reason).

## Build & Test Commands

```bash
# Build the entire solution
dotnet build RZ.Foundation.slnx

# Run all tests (note: --solution is required; `dotnet test <file>.slnx` is rejected)
dotnet test --solution RZ.Foundation.slnx
```

Both test projects are TUnit (`OutputType=Exe`, Microsoft.Testing.Platform), so they can also be run
directly, which is faster and supports tree-node filtering. Filter path is
`/Assembly/Namespace/Class/Method`, wildcards allowed:

```bash
# One project
dotnet run --project test/RZ.Foundation.AOT.Test/RZ.Foundation.AOT.Test.csproj -c Debug

# One class / one method
dotnet run --project test/RZ.Foundation.AOT.Test/RZ.Foundation.AOT.Test.csproj -c Debug --no-build -- --treenode-filter "/*/*/HttpReadStreamTest/*"
dotnet run --project test/RZ.Foundation.AOT.Test/RZ.Foundation.AOT.Test.csproj -c Debug --no-build -- --treenode-filter "/*/*/*/Timeout_maps_to_timeout"

# Create NuGet packages (PowerShell)
./build.ps1 <destination-path>
```

**Checking for warnings:** a plain `dotnet build` skips up-to-date projects and therefore *does not
re-report their warnings* — a newly-`[Obsolete]`d API can look clean when it is not. Confirm a
zero-warning state with:

```bash
dotnet build --no-incremental RZ.Foundation.slnx
```

## Solution Structure

- **`src/RZ.Foundation.AOT`** — AOT-compatible core library. Contains functional types (Outcome, ErrorInfo), extensions, helpers. Marked `IsAotCompatible=true` with JSON reflection disabled (uses source generators). `ImplicitUsings` is **enabled**.
- **`src/RZ.Foundation`** — Main library referencing AOT project. Adds JSON converters for LanguageExt types (Option, Seq, Set, Map) and JSON-over-HTTP extensions. This is the published NuGet package. `ImplicitUsings` is **disabled** — new files need explicit `using` directives.
- **`test/RZ.Foundation.AOT.Test`** — **TUnit**. `ImplicitUsings` enabled.
- **`test/RZ.Foundation.Test`** — **TUnit** as well. `ImplicitUsings` disabled.

## Key Technical Details

- **Target framework:** .NET 10.0, C# preview (`LangVersion=preview`)
- **Primary dependency:** LanguageExt.Core 4.4.9
- **Versioning:** MinVer (automatic semver from git tags)
- **Test runner:** Microsoft.Testing.Platform (configured in `global.json`)
- **Solution format:** `.slnx` (modern XML format)

## Architecture

### Core Types (in RZ.Foundation.AOT)

- **`Outcome<T>`** — The primary result type. Represents success (with data) or failure (with `ErrorInfo`). Supports monadic composition via `Bind`, `Map`, `Match`, and pipe operator `|` for error-handling chains (`@catch`, `failDo`, `@do`).
- **`ErrorInfo`** — Structured error with Code, Message, TraceId, DebugInfo, inner/sub errors, and stack trace. Integrates with OpenTelemetry `Activity.Current` for distributed tracing.
- **`ErrorInfoException`** — Bridges functional error handling with exception-based code.
- **`Prelude` (static class)** — Re-exports LanguageExt functions (`Some`, `None`, `Seq`, `Optional`) and adds `Try`, `TryCatch`, `On`, `@catch`, `failDo`, `@do` for railway-oriented programming.
- **`StandardErrorCodes`** — Error-code constants. Each code exists **twice**: a legacy PascalCase form (`NotFound`) and the current UPPER_SNAKE_CASE form (`NOT_FOUND`). **Use the UPPER_SNAKE_CASE form in new code.**
- **`ErrorFrom.Exception(Exception)`** — The single funnel from exceptions to `ErrorInfo`. Mapping order: `ErrorInfoException` → its own code; `TaskCanceledException` wrapping a `TimeoutException` → `TIMEOUT` (this is the shape `HttpClient` produces for its request timeout); any other `OperationCanceledException` → `CANCELLED`; `TimeoutException` → `TIMEOUT`; otherwise the `[ErrorInfo]` attribute code, else `UNHANDLED`. An `AggregateException` maps **all** of its `InnerExceptions` into `SubErrors` (each through the same rules); note its first inner exception also lands in `InnerError`, since `AggregateException.InnerException` is `InnerExceptions[0]`.

> There is no longer an `ErrorFrom.Exception(LanguageExt.Common.Error)` overload. Removing it also removed a call-site trap: while both overloads existed, passing a *derived* exception type (`ErrorFrom.Exception(new TaskCanceledException())`) failed to compile as ambiguous, because `Error` declares implicit conversions in both directions. Don't reintroduce an overload whose parameter type converts implicitly to or from `Exception`.

### HTTP extensions

- **`HttpExtension`** (`src/RZ.Foundation.AOT/Extensions/`) — `Outcome`-returning verbs on `HttpClient` (`Get`, `Post`, `Put`, `Patch`, `Delete`, `TrySend`), each with both `string?` and `Uri?` overloads; `Get` additionally takes an `HttpCompletionOption`. Response readers: `ReadString`, `ReadByteArray`, `ReadStream`. Also exposes the shared `HttpError(status, reasonPhrase, body?)` failure builder used by both modules.
- **`HttpJsonExtension`** (`src/RZ.Foundation/Extensions/`) — `PostJson`/`PutJson`/`PatchJson` (both URL forms), plus `DeserializedJson`, `ExpectJson`, `MustSucceed`, `CheckSucceed`, `ExtractError`. All JSON paths default to `RzRecommendedJsonOptions`; never let a `null` option set fall through to `JsonSerializerDefaults.Web`, or send and receive stop agreeing.
- `TrySend` is named that way deliberately: an extension member called `Send` would be shadowed by the `HttpClient.Send` instance method and could never be invoked.

**Response-disposal rule** — every reader disposes the `HttpResponseMessage` exactly once, *except* `ReadStream` on success, where ownership transfers to the returned `OwnedStream` and the response dies with the stream. `ReadStream` must dispose the response on **every** failure path (bad status *and* a throwing content read). This was a real leak; there are regression tests for both paths.

### Global Usings Convention

Both `src/RZ.Foundation.AOT/GlobalUsings.cs` and `src/CommonGlobalUsings.cs` import LanguageExt, Prelude, StandardErrorCodes, and JetBrains.Annotations globally. New source files in these projects get these automatically.

### JSON Serialization (in RZ.Foundation)

Custom `System.Text.Json` converters for LanguageExt types: `OptionJsonConverter`, `OutcomeConverter`, `SeqJsonConverter`, `SetJsonConverter`, `MapJsonConverter`. Uses `RzJsonDerivedTypeAttribute` for polymorphic type deserialization. AOT project uses source-generated `JsonSerializerContext` (no reflection).

### Patterns

- **Railway-oriented programming:** Chain operations with `Bind`/`Map`, handle errors with `| @catch(handler) | failDo(logError)`.
- **TryCatch:** Convert exceptions to `Outcome<T>` via `TryCatch(() => riskyOp())` (sync and async variants).
- **On handler:** `On(task).Catch(handler).BeforeThrow(action)` for fluent exception handling.
- **Side effects:** `failDo()` / `@do()` perform actions while preserving the original value.

## Naming Conventions

- **`const` fields are UPPER_SNAKE_CASE** — `public const string DELETE_VETOED = "delete-vetoed";`. This is the house standard and overrides the usual .NET guidance.
- Everything else is standard .NET: PascalCase types/members, camelCase locals.

## Testing Conventions

Both projects use **TUnit** — there is no xUnit or FluentAssertions in this repository.

- `[Test]` attribute, optional `[DisplayName("...")]`, `async ValueTask` return type.
- Assertions are awaited: `await Assert.That(x).IsEqualTo(y)`, `.IsTrue()`, `.IsNotNull()`, `.Contains(...)`, `.IsTypeOf<T>()`. Add context with `.Because("...")`.
- `[UsedImplicitly(ImplicitUseTargetFlags.Members)]` on the test class quiets analyzers.
- A fresh test-class instance is created per test.
- Test namespaces mirror source namespaces.
- Prefer strengthening an existing test over adding a near-duplicate one.

## Documentation Workflow

Design and planning documents live in `docs/`, as AsciiDoc (`.adoc`) files named `YYYYMMDD-<topic>.adoc`:

- `docs/IN-PROGRESS/` — work not yet finished.
- `docs/DONE/` — moved here once the work lands.

PlantUML diagrams may be embedded directly in the `.adoc`; **always use `!theme blueprint`**.