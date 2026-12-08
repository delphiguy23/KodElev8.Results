# IR-12 — Native union toolchain and Results interoperability

**Decision status:** Proposed, 8 December 2026. Independent Neon review is required before implementation.

**Audited source:** `delphiguy23/KodElev8.Results` `origin/main` at `17192a19848720e6e02fc7b0dc192e8cb8d4b932`.

**Related work:** [IR-12](https://kodelev8.atlassian.net/browse/IR-12), [IR-7](https://kodelev8.atlassian.net/browse/IR-7), [Infin8 discovery baseline](https://kodelev8.atlassian.net/wiki/spaces/SD/pages/9895938), [I8-71](https://kodelev8.atlassian.net/browse/I8-71), [I8-31 contract audit](https://kodelev8.atlassian.net/wiki/spaces/SD/pages/11075726).

## Proposed ADR

Keep both release-candidate packages and the legacy fluent/MVC entry points as the compatibility baseline. For the Infin8 proof of concept, use C# 15 union types internally in a .NET 11 consumer and project supported cases through a small, explicitly opted-in adapter. Keep the adapter local to the consumer until a second use case and IR-7 justify packaging it. If reusable native interop is approved, put it in a separate `net11.0` companion assembly with an explicit package reference. Build portable typed composition or HTTP projection independently if a .NET 10 consumer actually needs it. Keep CLR result and union types inside the host. Cross-service contracts use versioned DTOs, OpenAPI, and Problem Details.

A conditional union API on only the existing `net11.0` asset also isolates the syntax, but makes the same package expose different public contracts per TFM. It would complicate API validation, binary/consumer upgrades, analyzer behavior, and downstream libraries' own multitargeting. An app-local adapter or companion package makes adoption and rollback explicit. Using unions as the common package's public representation would require an SDK and target upgrade for callers that adopt that representation. The current multi-targeted package can continue to serve callers on its existing TFMs with their current source.

IR-7 owns the explicit registry/factory for `Something` object outcomes and the policy for unregistered types. Jira shows IR-7 as To Do with no reviewed policy recorded there. The proof supplies one operation-local decision table and rejects statuses outside that operation. That exception is a proof behavior and does not choose IR-7's unregistered-type policy. Resolve the portable outcome contract and compatibility decisions there before proposing a package.

## Package and API audit

| Package at the audited commit | Actual assets and dependencies | Public surface |
| --- | --- | --- |
| `KodElev8.Results` `1.0.0-rc.1` | `lib/{net8.0,net9.0,net10.0,net11.0}/Results.dll`. No NuGet dependencies. Uses `Microsoft.NETCore.App`. | `IResults`, `IResults<T>`, `ValueResults<T>`, `ResultsStatus`, `ResultsStatusBuilder<T>`, `ResultsTo` factories, guard/composition extensions, messages and formatting. `Results.Problem.IProblemDetails` and its generic counterpart expose only `Details`. |
| `KodElev8.Results.AspNetCore` `1.0.0-rc.1` | Same four TFM groups with `Results.AspNetCore.dll`, exact dependency on core `[1.0.0-rc.1]` and a `Microsoft.AspNetCore.App` framework reference per TFM. | Three `ToActionResult` overloads in namespace `Results` returning MVC `ActionResult`. Core-only consumers have no MVC, ORM or persistence reference. |

The old [IR-8 API baseline](../ir-8-api-baseline.md) snapshots an earlier single-target source. Use its API contract with the actual project files and [IR-9 QA handoff](../qa-handoff.md) for the extracted package and four-target matrix. [IR-10 independent QA](https://kodelev8.atlassian.net/browse/IR-10?focusedCommentId=10931) accepted the recorded candidate. [IR-11](https://kodelev8.atlassian.net/browse/IR-11) remains the publication gate. NuGet.org's exact-version flat-container endpoints returned 404 for both package IDs on the audit date. The proof builds fresh local packages from the audited tree for compatibility testing. Their bytes are independent of the accepted release artifacts.

The older “.NET 6+” language in discovery records is a historical compatibility goal. The actual package floor is `net8.0`. The proof tries package-only restore on `net6.0` and `net7.0` for both package IDs. Newer runtime compatibility needs its own SDK/TFM evidence. Microsoft runtime servicing and NuGet asset compatibility follow separate schedules.

| TFM and SDK selected | Runtime and Microsoft lifecycle | Legacy PackageReference proof | Native declaration |
| --- | --- | --- | --- |
| `net8.0` / 8.0.428 / C# 12 | 8.0.34. LTS, ended 2026-11-10. | Pass | Compiler rejects syntax. |
| `net9.0` / 9.0.321 / C# 13 | 9.0.23. STS, ended 2026-11-10. | Pass | Compiler rejects syntax. |
| `net10.0` / 10.0.404 / C# 14 | 10.0.15. LTS through 2028-11-14. | Pass | Compiler rejects syntax. |
| `net11.0` / 11.0.100 / C# 15 | 11.0.0. STS through 2028-11-14. | Pass | Pass on the TFM default without preview or a shim. |

C# 14 shipped with .NET 10 and has no native union declarations. C# 15 unions and language-level closed hierarchies stabilized during .NET 11 RC1 and shipped with .NET 11 GA on 10 November 2026. The C# 15 compiler recognizes union cases, emits conversions, and diagnoses incomplete switch expressions. The shipping declaration uses object-backed storage and the .NET 11 compiler/runtime contract, including the compiler-recognized `UnionAttribute`. Value-type cases can box. Early preview syntax and separate proposals for alternate layouts are insufficient evidence for a shipping feature. An open design issue awaiting ECMA integration can coexist with a shipped implementation. [C# 14](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-14) · [C# 15](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new) · [C# version defaults](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning) · [.NET 11 RC1 notes](https://github.com/dotnet/core/blob/main/release-notes/11.0/preview/rc1/csharp.md) · [Roslyn default language version](https://github.com/dotnet/roslyn/pull/84799) · [Union spec](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md) · [Generated layout proposal](https://github.com/dotnet/csharplang/blob/main/proposals/discriminated-unions/union-case-types-and-layout.md) · [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

| Alternative | Fit and cost |
| --- | --- |
| Hand-written closed record hierarchy | Portable with sealed cases and controlled constructors. An explicit visitor can require handlers for each case on older C# compilers. Conventional type-switches lack native union exhaustiveness. C# 15 `closed` is a separate language feature with its own rules. |
| [OneOf](https://github.com/mcintyre321/OneOf) | Generic case container with per-case `Match`/`Switch` delegates. Useful if older compilers need handler completeness. Adds dependency and an externally owned type if exposed in signatures. |
| [Dunet](https://github.com/domn1995/dunet) | Generates union cases and match helpers at compile time. Requires a compatible generator/toolchain and generated-API review. |
| [ErrorOr](https://github.com/amantinband/error-or) | Value-or-errors result library with typed errors and flow operations such as `Then` and `Match`. Adopting it would require mapping errors, status and metadata. |
| [FluentResults](https://github.com/altmann/FluentResults) | Result objects with success/failure reasons, metadata and composition. Useful as a behavior comparator, with a separate external model to translate. |

Third-party alternatives are a design comparison based on their upstream documentation. Before adopting one, pin a version and check its supported TFMs, license, dependency graph, and source/API compatibility.

## Compile proof and regression evidence

Run `bash spikes/ir-12-union-interop/run.sh` from the repository. It pins each SDK with a temporary `global.json`, archives the audited library source, packs into a temporary feed, and restores exact `PackageReference` versions with a clean cache. It runs the binaries on their target runtimes. The proof is outside the solution and is marked non-packable. See the [proof driver](../../spikes/ir-12-union-interop/run.sh) and [native adapter](../../spikes/ir-12-union-interop/Native.cs).

The SDK 11 test lifts existing results into a three-case lookup union, matches the success, missing and invalid cases, and projects them to MVC action objects. It also exercises the uninitialized union, an unsupported legacy status, the original legacy 404 projection and redaction of a legacy diagnostic. The intentional omitted case verifies compiler exhaustiveness under warnings-as-errors. The proof constructs action objects and checks their properties. Executed RFC 9457 wire output and its OpenAPI contract are POC tests.

| Negative probe | Observed diagnostic |
| --- | --- |
| Native declaration with the default language version on SDK 8, 9 or 10 | `CS8803` at the union declaration. Those compiler modes do not parse the union syntax. |
| SDK 10 targeting `net10.0` with `LangVersion=preview` | `CS0518`. The preview parser accepts the declaration syntax, then compilation fails because the earlier compiler expects `System.Runtime.CompilerServices.IUnion`. |
| SDK 11 targeting `net10.0` | `CS8803` on the C# 14 default. Forcing C# 15 fails with `CS0656` on the missing `UnionAttribute` constructor. A language-version override alone is insufficient. |
| SDK 11 targeting `net11.0`, with the `Invalid<T>` switch arm removed | `CS8509` identifies the missing case. The full switch compiles with zero warnings and covers the default/empty instance via the `null` arm. |
| Core and ASP.NET Core package restores targeting `net6.0` or `net7.0` | `NU1202` for both package IDs on both TFMs. |

Separately, SDK 11.0.100 ran `dotnet test KodElev8.Results.sln -c Release -warnaserror` from an archive of the audited commit. **824 tests passed** (206 per TFM). The original console and MVC package consumers built with zero warnings and ran on all four runtimes from an isolated feed and cache. `samples/verify-dependencies.py` passed, confirming exact assets and framework dependencies. These are developer reproductions, separate from IR-10's acceptance of the release artifact bytes.

## Proposed interoperability contract

| Concern | Existing | Proposed adapter behavior |
| --- | --- | --- |
| Typed outcome and errors | Mutable builder plus `Status`, `Value`, ordered string `Messages` and object-valued `Keys`. `Something<T>(value)` maps null to `NotFound`. No typed error model. | Cases reflect the operation, for example found value, missing, validation errors and conflict for a reservation. Use stable machine-readable codes and structured, allowlisted field errors. Keep internal diagnostics and legacy metadata separate from public fields. Define intentional null success as a case with a nullable payload, distinct from missing or an uninitialized union. Use an explicit mapping for each legacy status the operation accepts. Record any information loss on reverse conversion before adding that path. |
| `Map` | `Then` invokes a synchronous callback only on exact `Success`, normalizes other statuses to `Failure`, and converts a null callback result to `NotFound`. | Transform only the success value once and preserve the original error/case and its metadata on short-circuit. Define nullable success at the type boundary. Give created/updated/deleted their own mappings where the operation treats them as successful. |
| `Bind` | `Then` keeps result and task returns as payloads. Callers can await an outer task and use synchronous guards. | Compose a callback returning the next outcome and flatten it once. Preserve the input failure on short-circuit and the callback's failure when invoked. An explicit async overload should await once and propagate cancellation and unexpected exceptions to the host. |
| `Match` | Status predicates and `Is`/branch callbacks. `Validate` tests violation and `Is` tests acceptance. | Require one handler for every supported case, including a defined path for invalid/default input. Execute exactly one handler. Keep legacy guard semantics and existing overload resolution. |
| HTTP projection | MVC `ToActionResult` maps `UnAuthorized` and unknown statuses to 200, wraps 404 in `HttpResponseMessage`, and can expose `FromException` details on 500. CR/LF in legacy reason-phrase construction can throw. See [IR-6](../ir-6-guard-semantics.md). | Add a separately named host adapter for MVC. Consider a separate Minimal API projection after exercising its executed response and OpenAPI behavior. Use `200/201/202/204` where appropriate, a Location header for created resources, and an empty 204 body. Map expected errors deliberately to `400/401/403/404/409/422/429` as allowed by the published operation contract. Host auth owns challenge headers, and the rate limiter owns retry hints. Map unknown/default or unexpected failures to generic 500 and log privately with correlation. |

For the proposed HTTP adapter, status on the response must agree with `ProblemDetails.status`. Use a stable `type` identifier, predictable title, safe detail, and only documented extensions such as a public error code or opaque trace ID. Use `application/problem+json` for problem bodies and keep raw legacy messages, exception text, tenant-sensitive identifiers, union CLR names, and unrestricted `Keys` out of them. Test actual endpoint responses and OpenAPI rather than assuming MVC object construction guarantees serialization. [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457.html).

## Test matrix for the next decision

| Area | Covered by this spike or inherited | Proposed before adoption |
| --- | --- | --- |
| Toolchain and packages | SDK/TFM positive and negative matrix above. Legacy package consumers and IR-9 package dependency verification. | API and binary compatibility against the approved RC. Confirm package assets, dependencies and reference separation for every supported TFM. Test C# 15 consumer plus analyzer/IDE, and clean older consumers referencing only the existing packages. |
| Composition and model | Legacy fluent success, short-circuit and status normalization. Native case selection, default rejection at the HTTP boundary and one unsupported status probe. | Characterize all eight legacy statuses, unknown numeric status, nullable/empty/default values, thrown callbacks, cancellation, ordering and metadata. Prove Map identity/composition, Bind flattening/short-circuit and exactly one Match branch. IR-7 owns registry and unregistered-case tests. |
| HTTP | Original MVC object and wire regression suite. New projection verified at object level. | Contract/golden tests for every supported success and failure, headers and media type, sanitized detail, unknown outcomes, tenant isolation and no stack traces. Generate OpenAPI and consume the same JSON fixtures from .NET and Rust. |
| Publish modes and operations | Normal Release build and JIT execution. | Trimmed and Native AOT publish/run for opted-in configurations if required. Verify serializer source generation, metadata, and diagnostic output under those modes. Run representative endpoint and integration scenarios only after POC authorization. |

## Benchmark plan

Use BenchmarkDotNet in Release without a debugger. Pin SDK/runtime and dependency versions. Record OS, architecture, runtime/JIT/GC settings, sample counts and input seed. Compare identical semantics and input on .NET 11 across the legacy pipeline, portable records, an opt-in C# 15 adapter and any third-party finalist. Run legacy/portable baselines separately on .NET 10 to isolate runtime effects. Measure time per operation, throughput where applicable, bytes and Gen0 collections per operation. Inspect generated code or allocation traces if boxing differs from expectations.

- Construct and match success and errors with reference and value payloads. Include small and larger structs and default/invalid handling.
- Measure 1-, 5-, and 20-step Map/Bind chains, short-circuit at the front and back, predictable and mixed case distributions, and explicit async success and cancellation. Use equivalent metadata and pre-create inputs outside measured regions where appropriate.
- Measure legacy-to-typed conversion and HTTP projection separately from JSON encoding. Exercise a representative lookup and reservation-conflict request with the same payload and runner. Record allocation and throughput plus p50/p95 and error rate at fixed load. Keep database and network effects outside the microbenchmarks.
- Publish raw results and variance, and agree acceptable costs against the POC's latency/throughput budget before selecting a shared package. This spike records compile and run outcomes only.

## Infin8, ARTIKUL8 and migration risk

I8-71 can use the verified toolchain and adapter matrix as D14.01 input. A future Infin8 endpoint can exercise a lookup or reservation conflict behind its ASP.NET Core boundary. Tenant authorization, query visibility and data consistency remain host responsibilities. The current discovery consolidation favors a coarse service/fleet and versioned manifests, with adoption subject to the I8-19/I8-20 gates. Compare .NET 10 LTS with .NET 11 STS at the POC gate, since only the latter runs the native proof on its supported defaults. [Infin8 discovery handoff](https://kodelev8.atlassian.net/wiki/spaces/SD/pages/11337730).

I8-31's as-of audit reported a planned .NET runtime for ARTIKUL8. Use the later A8-125/A8-126 direction for the runtime boundary. ARTIKUL8's runtime API moved to Rust, with .NET 10 LTS retained for the EF Core migration runner. The runner owns schema migrations. It does not imply a Results or .NET 11 dependency for the service. Validate cross-language behavior against the versioned HTTP/OpenAPI and signed webhook contracts, including error and retry semantics, independently of how each process represents outcomes. This spike did not execute an ARTIKUL8 deployment. [A8-125 architecture ADR](https://kodelev8.atlassian.net/wiki/spaces/SD/pages/10978207) · [A8-126](https://kodelev8.atlassian.net/browse/A8-126).

- **Adoption and rollback.** Pilot a single internal handler behind an explicit app-local adapter. Roll back by removing that adapter from the endpoint and keeping the published wire behavior stable. Changes to wire status, bodies, headers or OpenAPI require a versioned rollout or contract approval.
- **Compatibility risks.** Additional union cases can break exhaustive switches. Added extension overloads can change source binding. An undefined/default union can be mistaken for success if ignored. Mutable legacy messages/keys can be aliased or lost. Review source and binary compatibility, keep case sets local to operations, and make conversions and metadata ownership explicit.
- **Release and deprecation.** No deprecation is proposed for this spike. Any later change to the legacy guards, statuses, MVC behavior or TFM availability requires consumer inventory, migration examples, notice, API/wire diff, and a separately approved versioning decision. .NET 8 and 9 remaining installable is distinct from Microsoft servicing them.
- **Review gate.** Neon reviews the exact commit, reproduces the proof, and evaluates the ADR. Resolve the IR-7 contract, choose an I8-71 POC target, and agree wire and performance acceptance criteria before implementing or distributing an adapter.
