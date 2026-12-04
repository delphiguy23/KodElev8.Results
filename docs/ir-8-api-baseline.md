# IR-8 public API and compatibility baseline

## Audit and verification

Audited `delphiguy23/KodElev8.Results` at `main` commit `c43ccb2f67816ad9ced6071430266ded10b9f0dd` (`More Tests`). The audit branch, local `origin/main`, and the remote `refs/heads/main` reported that SHA at the start of the audit on 2026-12-04. This document records the observed contract and proposes the first-release compatibility policy for review.

| Solution component | Role |
| --- | --- |
| [KodElev8.Results.sln](../KodElev8.Results.sln) | Visual Studio 17 solution with Debug and Release Any CPU configurations |
| [Results/Results.csproj](../Results/Results.csproj) | SDK-style class library targeting `net8.0`. Evaluated assembly name and default package ID are both `Results`. |
| [Results.Test/Results.Test.csproj](../Results.Test/Results.Test.csproj) | Non-packable xUnit project targeting `net8.0`, with a project reference to `Results`. |

`dotnet test KodElev8.Results.sln --nologo` exited **0** under Linux with selected SDK **11.0.100** and the installed **8.0.34** runtime for the `net8.0` test assembly. The console output below is verbatim.

```text
  Determining projects to restore...
  Restored /home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/Results.Test.csproj (in 3.32 sec).
  Restored /home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results/Results.csproj (in 3.32 sec).
  Results -> /home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results/bin/Debug/net8.0/Results.dll
/home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/Tests.cs(86,48): warning CS8625: Cannot convert null literal to non-nullable reference type. [/home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/Results.Test.csproj]
/home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/Tests.cs(84,17): warning CS0219: The variable 'text' is assigned but its value is never used [/home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/Results.Test.csproj]
  Results.Test -> /home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/bin/Debug/net8.0/Results.Test.dll
Test run for /home/agent/.t3/worktrees/KodElev8.Results/docs-ir-8-api-baseline-98b42cd262d95c55/Results.Test/bin/Debug/net8.0/Results.Test.dll (.NETCoreApp,Version=v8.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    37, Skipped:     0, Total:    37, Duration: 63 ms - Results.Test.dll (net8.0)
VSTEST_ARTIFACTS_DIRECTORY environment variable was not found, falling back to a user-private temporary directory. This is most likely caused by an outdated Microsoft.NET.Test.Sdk package reference in the test project.
```

## Public API snapshot

The library exports 12 types. Signatures below use the source namespaces, names, nullability and defaults. The two `ResultsExtension` classes are distinct. Generic parameters are unconstrained and both generic interfaces are invariant. The source has no `IResult<T>` (singular), `Guard` type or method, `Or`/ `OrElse` member, or explicit `Task<IResults<T>>` composition API. `Validate`, the `Is` overload with an else callback, and `OnNotFound` are the existing guard and fallback mechanisms.

### Result contracts and state

| Type | Declared public members |
| --- | --- |
| [`Results.IResults`](../Results/IResults.cs) | `ResultsStatus Status { get; }`, `List<string> Messages { get; }`, `Dictionary<string, object> Keys { get; }`, `string ToMultiLine(string delimiter = "")`, `string ToString()` |
| `Results.IResults<T> : IResults` | `T Value { get; }` plus inherited members |
| [`Results.ResultsStatus`](../Results/ResultsStatus.cs) | `int` enum with `Success = 0`, `Created = 1`, `Updated = 2`, `Deleted = 3`, `NotFound = 4`, `UnAuthorized = 5`, `Failure = 6`, `BadRequest = 7` |
| [`Results.ValueResults<TValue> : IResults<TValue>`](../Results/ValueResults.cs) | `[Serializable]` class with `ResultsStatus Status { get; set; }`, `TValue Value { get; set; }`, `List<string> Messages { get; protected set; }`, `Dictionary<string, object> Keys { get; }`, read-only `bool` properties `Success`, `Created`, `Updated`, `Deleted`, `NotFound`, `Failure`, `BadRequest`, plus `override string ToString()` and `string ToMultiLine(string delimiter = "")` |
| [`Results.Problem.IProblemDetails`](../Results/Problem/IProblemDetails.cs) | `object Details { get; }` |
| `Results.Problem.IProblemDetails<TProblem>` | `TProblem Details { get; }`. This interface is independent of the non-generic interface. Both are currently unused in the result classes and adapters. |

`ValueResults<TValue>` exposes no public constructor. Its three internal constructors take `ResultsStatus`, `IResults<TValue>`, or `IResults`. The status constructor initializes fresh mutable collections and `Value = default!`. The copy constructors share the source list and dictionary, copy status, and either copy the typed value or use `default!` for the untyped input. Each Boolean property checks one exact status. There is no `UnAuthorized` property. `ToString()` calls `ToMultiLine("")`, which formats the messages only.

### Builder

[`Results.Builder.ResultsStatusBuilder<T> : ValueResults<T>`](../Results/Builder/ResultsStatusBuilder.cs) inherits the public properties and formatters. Its public constructor is `ResultsStatusBuilder(ResultsStatus status)`. Each method below mutates and returns the same `ResultsStatusBuilder<T>`.

| Signature | Observed behavior |
| --- | --- |
| `PrependMessage(string message)` | Inserts the message at index 0. |
| `WithMessageFormat(string message, params object[] paramList)` | Appends `string.Format(message, paramList)` using current culture. Bad format strings can throw. |
| `WithMessage(string message)` | Appends one message. |
| `WithMessage(IEnumerable<string> messages)` | Checks `Any()`, then appends with `AddRange`. A sequence can be traversed twice. |
| `WithMessagesFrom(IResults results)` | Appends the source messages in order. |
| `WithValue(T value)` | Replaces the value. |
| `WithKeysFrom(IResults results)` | Shallow-copies keys and overwrites existing entries with matching keys. |
| `WithKey(string key, object value)` | Adds or overwrites one key. |
| `FromResults(IResults results)` | Appends messages and copies keys, preserving the destination status. For a generic runtime type, reflects a property named `Value` and assigns it only if its value matches `T`. An incompatible or null value leaves the destination value in place. |
| `FromException(Exception exception)` | Appends `exception.Message` and `exception.ToString()` in that order. Status and value are preserved. |
| `GetValueOrDefault(T value)` | Ignores its argument. Replaces every string value with the empty string. For other types, retains an existing non-null value or assigns `default!`. |

### Factories

All entries are public static methods on [`Results.ResultsTo`](../Results/ResultsTo.cs). The table expands all 37 overloads. `B<T>` denotes `ResultsStatusBuilder<T>`. The argument to each payload or message overload is named `value`.

| Factory | `Name()` | `Name<TValue>()` | `Name(object value)` | `Name<TValue>(TValue value)` | `Name<TValue>(string value)` |
| --- | --- | --- | --- | --- | --- |
| `Success` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | — |
| `Created` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | — |
| `Deleted` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | — |
| `Updated` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | — |
| `NotFound` | `IResults` | `B<TValue>` | — | `B<TValue>` | `B<TValue>` |
| `UnAuthorized` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | `B<TValue>` |
| `Failure` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | `B<TValue>` |
| `BadRequest` | `B<object>` | `B<TValue>` | `B<object>` | `B<TValue>` | `B<TValue>` |

Factories create fresh builders. Parameterless overloads use default values. The two parameterless `Updated` overloads produce `Deleted`. Other entries use the named status. The `object` and `TValue` overloads assign the payload, and the explicit `string` overloads append a message. String calls depend on overload resolution, so preserve the signatures and verify the intended binding when migrating callers.

| Additional factory | Observed behavior |
| --- | --- |
| `ResultsStatusBuilder<TValue> Something<TValue>(TValue? value)` | Null produces `NotFound` with a default value. Every non-null value, including `false`, `0`, and `""`, produces `Success` with that payload. |
| `ResultsStatusBuilder<TValue> Something<TValue>(IResults<TValue> value)` | Creates a new builder and calls `FromResults`. Preserves `Success`, `Created`, `Updated`, `Deleted`, `NotFound`, `BadRequest`, and `Failure`. `UnAuthorized` and undefined status values become `Success`. A null result reference throws. |

### Status, validation, and composition extensions

All entries are public static methods on [`Results.Extension.ResultsExtension`](../Results/Extension/ResultsExtension.cs).

| Signature | Observed behavior |
| --- | --- |
| `bool IsSuccess(this IResults result)`, `bool IsCreated(this IResults result)`, `bool IsUpdated(this IResults result)`, `bool IsDeleted(this IResults result)`, `bool IsNotFound(this IResults result)`, `bool IsFailure(this IResults result)`, `bool IsBadRequest(this IResults result)` | Each checks a single status exactly and returns false for a null receiver. There is no `IsUnAuthorized`. |
| `bool IsNotFoundOrBadRequest(this IResults result)` | Matches `NotFound`, `BadRequest`, or `Failure`. Null returns false. |
| `IResults OnNotFound(this IResults result, Func<IResults> func)` | Calls the fallback once for `NotFound`, returning its result. Otherwise returns the original reference, even if null. |
| `IResults<T> ToResults<T>(this T value)` | Calls the raw-value `ResultsTo.Something<T>` overload. |
| `IResults<T> Is<T>(this IResults<T> results, Func<T, bool> predicate)` | Returns the original on a non-success status. Returns fresh `Failure` with `Value is null` for a null success value or `Predicate results to false` if the predicate rejects it. A passing result retains identity and metadata. |
| `IResults<T2> Is<T1, T2>(this IResults<T1> results, Func<T1, bool> condition, Func<IResults<T1>, IResults<T2>> then)` | Calls the condition on `Value` regardless of status and returns the then callback's output when true. False produces a successful Boolean result and casts it to `IResults<T2>`. This works for `T2 = bool` and throws `InvalidCastException` for other types. |
| `IResults<T2> Is<T1, T2>(this IResults<T1> results, Func<T1, bool> condition, Func<IResults<T1>, IResults<T2>> then, Func<IResults<T1>, IResults<T2>> @else)` | On exact `Success`, calls the condition and exactly one callback with the original result. Otherwise returns fresh `Failure<T2>` populated by `FromResults`, skipping both callbacks and the condition. |
| `IResults<T> Validate<T>(this IResults<T> results, Func<T, bool> predicate, string message)` | Returns the original on non-success. On success, true denotes a validation violation and yields fresh `Failure` with the message. False yields fresh `Success` with the original value. Either fresh result drops prior metadata. |
| `IResults<T> Validate<T>(this T results, Func<T, bool> predicate, string message)` | Applies the same true-means-violation rule to a raw value. A passing null can become `Success` with a null payload. |
| `IResults<T2> Then<T1, T2>(this IResults<T1> results, Func<T1, T2> predicate)` | Only exact `Success` calls the transform. Wraps its return via raw-value `Something<T2>`, making null `NotFound` and otherwise `Success`, with new metadata collections. A returned result or task remains a payload. Every other status yields fresh `Failure<T2>` populated by `FromResults`. |

Callbacks run synchronously and exceptions propagate. Where callbacks receive a value directly, only the single-predicate `Is<T>` explicitly checks a null success payload first. Null result references are outside the declared contract. Status-pattern checks handle them as documented, while the two-argument branching `Is` dereferences them and `Then` or the three-argument branching `Is` reaches `FromResults` and throws. The method arities here count arguments after the receiver.

### Messages and formatting

| Public static member | Observed behavior |
| --- | --- |
| [`Results.Extension.MessageExtension.Containing(this List<string> source, string toCheck) : bool`](../Results/Extension/MessageExtension.cs) | Uses case-sensitive `string.Contains` for each entry until a match. Empty or null source returns false. A null entry or a null search term can throw when evaluated. |
| `Results.Extension.MessageExtension.Flatten(this List<string> source) : string` | Null or empty list yields `""`. Otherwise writes each entry as one line with `StringBuilder.AppendLine`, including the final platform newline. An embedded comma is preserved and a null entry adds a blank line. |
| [`Results.Formats.MultiLineFormatter.ToMultiLine(string delimiter, List<string> messages) : string`](../Results/Formats/MultiLineFormatter.cs) | For a nonblank delimiter, appends it after every entry, including the last. For a null, empty, or whitespace-only delimiter, joins using a literal space only when the builder is nonempty and neither boundary already has a literal space. Existing spaces and embedded line breaks are preserved. Empty list yields `""`. A null list throws and a null entry can throw on the whitespace-delimiter path. |

### MVC adapter

[`Results.ResultsExtension`](../Results/ResultsExtension.cs) exports three public static extensions returning `Microsoft.AspNetCore.Mvc.ActionResult`.

- `ToActionResult<T>(this IResults<T> result)`
- `ToActionResult(this IResults result)`
- `ToActionResult<T, T1>(this IResults<T> result, T1 value)`

The table describes returned MVC objects before execution. Host formatters and middleware can affect wire behavior.

| Status | Generic | Non-generic | Generic with explicit payload |
| --- | --- | --- | --- |
| `Success` | `OkObjectResult(result.Value)` (200) for non-null value, else `OkResult` (200) | `ObjectResult(result.Keys)`, no explicit status, for any non-null keys dictionary including empty. A null keys dictionary gives `ObjectResult(HttpResponseMessage)` whose payload has status 200. | `OkObjectResult(value)` (200) for non-null explicit value, else `OkResult` (200) |
| `Created` | `CreatedResult("", result.Value)` (201) | `ObjectResult(null)`, 201 | `ObjectResult(null)`, 201 |
| `Updated` | `AcceptedResult` (202) | `ObjectResult(null)`, 202 | `ObjectResult(null)`, 202 |
| `Deleted` | `NoContentResult` (204) | `ObjectResult(null)`, 204 | `ObjectResult(null)`, 204 |
| `NotFound` | `NotFoundObjectResult(HttpResponseMessage)` (404) | Same | Same |
| `UnAuthorized` or undefined | `OkResult` (200) | Same | Same |
| `Failure` | `ObjectResult(result.Messages.Flatten())`, 500 | Same | Same |
| `BadRequest` | `ObjectResult(result.Value)`, 400 | `ObjectResult(null)`, 400 | `ObjectResult(null)`, 400 |

Each overload eagerly reads messages and creates an `HttpResponseMessage`. For the 404 payload, its status is 404 and its reason phrase is `ToMultiLine(";")` when messages exist. A missing message leaves the default HTTP reason phrase. Several other paths assign a reason phrase to a response object they discard. CR/LF in the assembled message can throw when those assignments execute, including generic success and the overloads that assign a reason phrase on failure. Null receiver or null message list also fails before mapping. A 404 payload is an `HttpResponseMessage` object serialized by the MVC host. Both `IProblemDetails` interfaces are independent of this mapping.

## Dependency graph and extraction boundary

The [resolved dependency graph](ir-8-dependency-graph.tsv) records every package/project node and immediate dependency edge from both `obj/project.assets.json` files for `net8.0`. The Results restore has 162 package nodes, including direct MVC. The test restore has 185 package nodes plus the Results project node. The test closure selects some newer versions than the library closure, including `Newtonsoft.Json` 13.0.1 versus 11.0.2. Test restore success therefore covers a different graph from a clean consumer of the current library. Restore with `dotnet restore KodElev8.Results.sln --nologo` to regenerate the assets for comparison. The edge column records each dependency's declared requirement and the node column records the version actually selected.

| Project | Direct project and package references |
| --- | --- |
| Results | Zero project references. `Microsoft.AspNetCore.Mvc` 2.2.0. |
| Results.Test | `../Results/Results.csproj`. `Microsoft.NET.Test.Sdk` 17.6.0, `Moq` 4.20.72, `xunit` 2.4.2, `xunit.runner.visualstudio` 2.4.5, `coverlet.collector` 6.0.0, `FluentAssertions` 7.0.0. The runner and collector declare `PrivateAssets=all` and restrict included assets to runtime, build, native, contentfiles, analyzers, and buildtransitive. |

Both projects use `Microsoft.NET.Sdk` and its implicit `Microsoft.NETCore.App` framework reference. Core uses runtime collections, LINQ, reflection, text formatting, conversion and exceptions. The adapter additionally uses BCL `System.Net.Http.HttpResponseMessage` and `System.Net.HttpStatusCode` plus MVC result types. The MVC package pulls in MVC Core, Razor and views, routing, hosting and HTTP abstractions, JSON formatters, Roslyn and supporting packages. Neither project declares `Microsoft.AspNetCore.App` as a framework reference. There are no EF Core, ORM, database driver, repository, or persistence project dependencies in either restored graph or in library source. The historical persistence context in IR-5 does not identify code to remove from this repository.

For IR-5, remove the direct `Microsoft.AspNetCore.Mvc` 2.2.0 reference from the standalone core and move the three `ToActionResult` extensions out of its compiled assembly. Keep the core a regular SDK-style library with only `Microsoft.NETCore.App`. The proposed optional MVC adapter references core and uses the matching `Microsoft.AspNetCore.App` shared framework. Preserve the adapter's extension namespace and signatures for source migration where feasible. Keep test dependencies confined to test projects. Verify an independent console package consumer restores without persistence dependencies, the MVC package, or an ASP.NET Core framework reference. Verify MVC consumers separately. Moving the extension class to another assembly changes the legacy binary binding unless a tested compatibility mechanism supplies its old identity.

## Framework and toolchain compatibility

Both projects evaluate to `TargetFramework=net8.0`, `LangVersion=12.0`, `Nullable=enable`, and `ImplicitUsings=enable`. The repository has no `global.json` or explicit `LangVersion` override. Installed SDKs and runtimes are listed below. The selected SDK version and the target/runtime version are independent.

| Target | Local SDK / runtime | TFM default C# | Verified baseline | Proposed candidate |
| --- | --- | --- | --- | --- |
| `net8.0` | 8.0.428 / 8.0.34 | 12 | Both projects target it. All 37 tests passed using SDK 11.0.100. | Build, pack, and exercise exact-TFM assets in a clean consumer. |
| `net9.0` | 9.0.321 / 9.0.23 | 13 | No dedicated target or execution evidence. | Build, pack, and exercise exact-TFM assets in a clean consumer. |
| `net10.0` | 10.0.404 / 10.0.15 | 14 | No dedicated target or execution evidence. | Build, pack, and exercise exact-TFM assets in a clean consumer. |
| `net11.0` | 11.0.100 / 11.0.0 | 15 | SDK used to build and run the `net8.0` test target. No dedicated target or execution evidence. | Build, pack, and exercise exact-TFM assets in a clean consumer. |

Use `TargetFrameworks=net8.0;net9.0;net10.0;net11.0` for the candidate and use a pinned .NET 11 SDK in CI with the corresponding runtimes installed. Keep shared code within C# 12 and preserve nullable annotations across targets. Insert target-specific code only for a demonstrated platform requirement. Verify the exact asset selected from the packed artifact on each TFM. A newer SDK building the existing library provides no runtime coverage for its own TFM. Neither `net6.0` nor `net7.0` is in the current or proposed matrix. The matrix measures package compatibility. Microsoft runtime servicing follows its separate support lifecycle. [TFM documentation](https://learn.microsoft.com/en-us/dotnet/standard/frameworks/) · [C# defaults](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning) · [Microsoft runtime lifecycle](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

Nullable metadata expresses intent, while the implementation uses `default!` for result values and allows null at runtime. `Something<TValue>(TValue? value)` accepts nullable input, but neither `Value` nor status predicates express a nullability relationship to the compiler. The tests deliberately pass a null to `Success<string>` and produce CS8625. Null receiver and null message behaviors also vary by method.

Trimming and Native AOT readiness are unverified. `FromResults` reflects the runtime type for a property named `Value`, with no preservation annotations. It can already miss a non-generic implementation or an explicitly implemented property. IR-5 and IR-6 should agree on typed value propagation that can be checked at compile time, including compatible cross-type payloads, custom implementations and nulls. `[Serializable]` supplies metadata and no evidence of serializer compatibility. Treat MVC serialization and Native AOT as separate adapter concerns. If core advertises trimming or AOT, require analyzer results and clean consumer publishes and runs that exercise value copying under trimming and Native AOT before declaring support. [Native AOT documentation](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

## Local consumer inventory

Read-only scan of the 28 Git roots under `/workspace` on 2026-12-04. Checked tracked C#, F#, VB, project/solution files, MSBuild props/targets, config, JSON, lock, Markdown and YAML using `git grep -I -E`. Searched for `KodElev8.Results`, the word forms `IResult` and `IResults` (including occurrences inside `Task<...>`), `ResultsTo`, `ValueResults`, `ResultsStatusBuilder`, `using Results...` and `Results/Results.csproj` (also with a backslash). The bare Gaia repo was scanned at `HEAD`. A second `rg` pass covered matching non-ignored working files, excluding build output and vendored dependencies. No external source consumer, package reference, project reference or async call site matched in this scope.

| Repositories / checkouts | Observed matches |
| --- | --- |
| `KodElev8.Results` at `c43ccb2f6781` | 11 files. The solution and test project reference the library, the test suite exercises the result API, and the README uses `Results.Extension`. The remaining hits are library definitions and internal usage. |
| `KodElev8-Gaia` bare repo at `9b84f10280b8` | No matches in the audited tree. |
| `KodElev8-Gaia-gx{62,84,93,100,116,122,137,138,142,143,145,149,150,151,152,164,167,174}`, `KodElev8-Gaia-k8-29`, `KodElev8-Gaia-messenger` | No matches across these 20 worktrees. |
| `KodElev8-Ideas`, `KodElev8-Ideas-k8-17`, `KodElev8.KlinikaOS`, `KodElev8.Website`, `KodElev8.Website-k8-17`, `kodelev8-infra` | No matches across these six checkouts. |

This inventory covers local checked-out files and the bare repository's current tree. Repos outside `/workspace`, historical refs, ignored files, indirect consumers and deployed binaries were outside the search scope.

## Known gaps and regression priorities

- **Status propagation.** Parameterless `Updated` produces `Deleted`. `Something(IResults<T>)` converts unauthorized and unknown statuses to success. `Then` and the three-argument branching `Is` normalize every non-success status to failure. Define expected behavior before changing status transitions.
- **Conditional composition.** Single-predicate `Is` uses true for acceptance and `Validate` uses true for rejection. The then-only branch evaluates even on a failed result and can throw on its false path. There is no named Guard, Or or async contract. Cover exact callback counts, missing and explicit fallbacks, nested result/task payloads and exception propagation before designing an async API.
- **Mutation and value copy.** Result properties hand callers live mutable collections. Builder copies append messages and overwrite duplicate keys with shallow references. Reflection-based value copy can skip custom implementations and can propagate a getter exception after copying messages and keys. `GetValueOrDefault` ignores the fallback argument. Characterize these behaviors before changing storage, nullability or defaults.
- **HTTP and error data.** Unauthorized falls through to 200. Overloads differ in body, status metadata, and handling of nulls. Exception conversion includes the full exception string and the 500 body flattens messages, so failure details can reach callers. CR/LF can cause reason-phrase assignment to throw. Test both returned MVC objects and executed responses, including content type, serialization and null-body behavior.
- **Current suite.** [Tests.cs](../Results.Test/Tests.cs) covers wrapping, exception-to-failure status, basic conditions and branching, chained validation, selected status predicates and `OnNotFound`. Status tests for Created/Updated/Deleted use mocks and skip factory defects. The test named `WhenNonIResultValidateFailThenFailure` actually uses the result receiver. The null wrapping assertion uses a composite predicate that accepts three statuses. Adapter responses, formatter edge cases, builder merge semantics, the then-only false branch, unauthorized behavior, trimming and packed consumers lack targeted coverage.
- **Packaging evidence.** Current project files carry no explicit release package metadata, and the tracked tree lacks the `LICENSE` file referenced by the README. The README example imports FluentAssertions, which is a test dependency. IR-5 and IR-11 should confirm the license and use a package-only example for installation and smoke verification.

## Proposed breaking-change policy

Use SemVer 2.0.0 for the first public package line. Patch releases preserve the published contract while fixing compatible defects. Minor releases add compatible features. Major releases carry incompatible changes. Assign prerelease versions to candidates. Document any behavior change that can alter control flow, HTTP status or body, message formatting, null handling, or metadata even when signatures stay the same. A known quirk remains observable until a reviewed decision records the replacement, compatibility impact and migration path. [SemVer 2.0.0](https://semver.org/)

- **Source compatibility** means existing code recompiles against the candidate on an agreed TFM. Preserve namespaces, types, overload resolution, generic constraints and variance, public/protected access, named arguments, optional argument defaults, nullable contract and enum names and numeric values. Test existing extension imports and representative custom implementations. A package-reference change to opt into the adapter must be documented.
- **Binary compatibility** means a consumer compiled against a supported previous package still loads and runs with the new binaries. Preserve assembly and type identity and member signatures within a released major line, validated per TFM. The audited project-reference build has no verified binary migration guarantee to a split package. Retaining namespace names alone does not preserve assembly binding. For the initial package transition, document a rebuild unless a shim or type-forwarding strategy is proven with a precompiled consumer.
- **Behavior compatibility** covers status transitions, callbacks, the value and collection contract, message output and adapter responses. Changes such as renumbering status values, fixing unauthorized HTTP mapping, removing a target, or introducing an ambiguous overload require review as breaking changes. Record each approved baseline delta and test its replacement before the first stable release.

## Release handoff checklist

| Ticket | Required handoff and acceptance evidence |
| --- | --- |
| [IR-5](https://kodelev8.atlassian.net/browse/IR-5) | Audit the source and dependency changes against this snapshot. Extract a persistence-free core, move the MVC adapter, and record package IDs, assembly identities, TFMs, license, README and source metadata. Inspect the packed archive and a clean console restore for unwanted MVC or persistence dependencies. Supply the exact source commit, versioned candidate `.nupkg`, SHA-256, artifact location, developer results, and migration notes. |
| [IR-6](https://kodelev8.atlassian.net/browse/IR-6) | Review guard terminology, true/false and fallback rules, exception details, payload and metadata propagation, and all three HTTP overloads. Record accepted semantics and each intentional baseline delta. Supply expected results and developer tests for fluent and imperative calls. Decide separately which missing APIs belong in the first release. |
| [IR-9](https://kodelev8.atlassian.net/browse/IR-9) | Supply regression tests and CI restore/build/test/pack results for all agreed TFMs. Include negative and edge cases, sync/async expectations agreed in IR-6, API comparison, and clean console and MVC samples using `PackageReference` to the exact local-feed candidate. Provide SDK/runtime prerequisites, isolated setup, exact commands, expected outcomes, developer logs and an acceptance checklist keyed to the artifact. |
| [IR-10](https://kodelev8.atlassian.net/browse/IR-10) | Independently restore and run the supplied artifacts in an isolated cache/feed. Record source commit, harness revision, version, artifact URI and SHA-256, SDK/runtime versions, commands, and actual results by criterion and TFM. Check package metadata, restore graph and README examples. Missing inputs block QA. Reproducible failures go back to the responsible implementation ticket. Explicitly accept only the exact verified candidate. |
| [IR-11](https://kodelev8.atlassian.net/browse/IR-11) | Verify the approved ID/version, metadata, license, README, dependencies, supported targets, release notes, immutable source tag and accepted artifact hash. Publish the accepted bytes after independent QA. Any changed artifact requires a new verification decision. Record the NuGet URL and delegate a clean-cache public install/build/run smoke of the exact published version to QA. Track failures for a corrective release. |
