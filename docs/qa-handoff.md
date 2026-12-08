# IR-9 QA handoff package

This document is the developer-to-QA handoff for [IR-9](https://kodelev8.atlassian.net/browse/IR-9)
(regression suite, CI framework matrix and runnable QA artifacts). It gives the independent QA
role (IR-10) everything required to verify the `1.0.0-rc.1` candidate in an isolated environment:
artifact identity, prerequisites, exact commands, expected outcomes, developer logs and the
acceptance checklist. QA ownership stays with IR-10; this handoff does not transfer it.

Baseline documents: [IR-8 API baseline](ir-8-api-baseline.md) (agreed contract) and
[IR-6 guard/message/HTTP semantics](ir-6-guard-semantics.md) (pinned semantics, no deltas in IR-9).

> **IR-11 release update (`2.0.0-rc.1`):** Because `Kodelev8.Results` `1.0.0` was already
> published on NuGet.org (2025-01-22, commit `c43ccb2f67816ad9ced6071430266ded10b9f0dd`,
> `net8.0` + `Microsoft.AspNetCore.Mvc 2.2.0`), `1.0.0-rc.1` would sort below `1.0.0` in
> SemVer 2.0.0 and `1.0.0` cannot be overwritten. Under IR-11, the release version was bumped
> to **`2.0.0-rc.1`** (reflecting the breaking extraction of `KodElev8.Results.AspNetCore`),
> `ContinuousIntegrationBuild=true` was enabled in `.github/workflows/ci.yml`, and the
> canonical release artifacts are the archived `main` CI `candidate-packages` `.nupkg` files
> verified and recorded on Jira `IR-11`. The IR-9 historical log below is preserved as-is.

## Artifact identity

| Item | Value |
| --- | --- |
| Candidate packages | `KodElev8.Results.1.0.0-rc.1.nupkg`, `KodElev8.Results.AspNetCore.1.0.0-rc.1.nupkg` |
| Library source commit packed | `5b4b864612c3d81fdaa94a7aaa45358747917066` |
| Recording commit (this document) | the single child commit of the source commit above on `feat/ir-9-regression-ci-qa-artifacts`; full SHA in the IR-9 Jira comment |
| SHA-256 (core) | `d2d98b6bdfb0fc5647bd78158c94b5131b681aff28edc9c6e99c621afa685270` |
| SHA-256 (AspNetCore) | `05fdc1568af3a4c5658a49fa53691762a5e6bcb5d96a615e035109407434df56` |
| Local artifact location | `artifacts/packages/` (gitignored; produced by the pack command below from the recorded commit) |
| CI artifact location | GitHub Actions run for the recording commit uploads `candidate-packages` (the `.nupkg` files and `SHA256SUMS.txt`) |

The packages were packed from the library source commit recorded above and that commit is
embedded in each `.nuspec` (`<repository commit="…">`); `samples/verify-dependencies.py`
prints it. The recording commit only adds this hash table on top of the source commit
(tests, samples, CI and docs are otherwise identical). Both artifacts embed the
`MIT` license expression, `README.md`, `LICENSE` and deterministic builds.

**Byte reproducibility caveat:** pack is deterministic for the assembly contents, but the
`.nupkg` bytes are not byte-stable across runs or checkout paths (zip entry timestamps follow
pack time and the embedded portable PDBs record absolute source paths). Treat the recorded
SHA-256 as the signature of the exact bytes verified here; commands from the recorded commit
reproduce functionally identical packages. CI additionally uploads its own packed bytes for
the same commit.

## Prerequisites

| Requirement | Minimum |
| --- | --- |
| .NET SDK | 11.0.1xx (builds every TFM; local baseline used 11.0.100) |
| .NET runtimes | 8.0.x, 9.0.x, 10.0.x, 11.0.x installed (tests and samples execute per TFM) |
| Python | 3.x with stdlib only (optional; `samples/verify-dependencies.py`) |
| OS | Linux verified; any OS with the SDKs above should behave the same |
| Feed | none — samples use only the local feed `samples/NuGet.Config` → `../artifacts/packages` |

Agreed framework matrix (unchanged from the IR-8 baseline):

| Target | Test assembly executed on | Package asset |
| --- | --- | --- |
| `net8.0` | .NET 8.0.34 | `lib/net8.0/Results.dll` |
| `net9.0` | .NET 9.0.23 | `lib/net9.0/Results.dll` |
| `net10.0` | .NET 10.0.15 | `lib/net10.0/Results.dll` |
| `net11.0` | .NET 11.0.0 | `lib/net11.0/Results.dll` |

All four SDK lines are GA (11.0.x GA since November 2026); no preview SDK setup is required.

## Isolated execution procedure

From a clean checkout of the recording commit, with no other feeds configured
(`samples/NuGet.Config` clears all sources and adds only `../artifacts/packages`):

```bash
# 1. Restore, build and test the solution (all four TFMs, warnings as errors)
dotnet restore KodElev8.Results.sln
dotnet build KodElev8.Results.sln -c Release --no-restore -warnaserror
dotnet test  KodElev8.Results.sln -c Release --no-build

# 2. Pack the candidate into the local feed location the samples restore from
dotnet pack KodElev8.Results.sln -c Release --no-build -o artifacts/packages

# 3. Verify the artifact bytes you are testing
sha256sum artifacts/packages/*.nupkg

# 4. Build and run the PackageReference consumer samples per TFM
dotnet build samples/CleanConsoleConsumer -c Release -warnaserror
dotnet build samples/MvcConsumer          -c Release -warnaserror
for tfm in net8.0 net9.0 net10.0 net11.0; do
  dotnet run --project samples/CleanConsoleConsumer -c Release -f "$tfm" --no-build
  dotnet run --project samples/MvcConsumer          -c Release -f "$tfm" --no-build
done

# 5. Optional: re-check packed nuspec/dependency graph and restored sample graphs
python3 samples/verify-dependencies.py
```

Both samples reference the packed `.nupkg` files via `PackageReference` from the local feed
(never `ProjectReference`) and fail visibly: any incorrect outcome prints `FAIL` lines to
stderr and exits non-zero.

## Expected outcomes

- `dotnet build` — succeeds with 0 warnings, 0 errors on all four TFMs.
- `dotnet test` — `Passed! - Failed: 0, Passed: 206, Skipped: 0, Total: 206` per TFM
  (`net8.0`, `net9.0`, `net10.0`, `net11.0`).
- `dotnet pack` — creates both `.nupkg` files under `artifacts/packages/`.
- Console sample, per TFM — one line:
  `<TFM> on .NET <runtime>: Success (20); guard parity, Is messages, exception details and null mapping verified`.
- MVC sample, per TFM — one line:
  `<TFM> on .NET <runtime>: ToActionResult matrix verified for all three overloads across all eight statuses`.
- `verify-dependencies.py` — per package and per sample/TFM lines with no assertion errors;
  core package has no dependencies, the MVC package depends only on `KodElev8.Results`
  plus the `Microsoft.AspNetCore.App` framework reference, and each sample restores only
  the expected packages.

### Regression suite scope (206 tests)

| Area | Coverage |
| --- | --- |
| Success/failure & wrapping | `Tests.cs`, `FactoryRegressionTests` (factory statuses, overload binding, `Updated()` quirk, undefined status) |
| Guards | `GuardSemanticsTests` (`Validate`, three `Is` overloads, `OnNotFound`, callback counts, messages), `CompositionRegressionTests` (condition evaluation on non-success, null payloads, exception propagation, overload binding) |
| `Then` | `Tests.cs` chains, `GuardSemanticsTests`, `CompositionRegressionTests` (null → `NotFound`, result/task payloads not unwrapped, non-success normalization theory) |
| `Or` | no `Or`/`OrElse` member exists (IR-6 audit); `IsNotFoundOrBadRequest` membership incl. null receiver is pinned |
| Messages | `GuardSemanticsTests` ordering, `FormatterRegressionTests` (`ToMultiLine` delimiter edges, `Containing`, `Flatten` null/empty/comma/newline) |
| Exception conversion | `GuardSemanticsTests` (`FromException` order), `CompositionRegressionTests` (callback exception propagation), `BuilderRegressionTests` (getter exception after message copy) |
| Fluent vs imperative | `GuardParityTests` (state and HTTP output equality), `CleanConsoleConsumer` sample |
| Async composition | documented contract only: callbacks synchronous, `Task` payloads never awaited, guards on awaited async results (`CompositionRegressionTests`) |
| HTTP mappings | `HttpMappingTests` (returned MVC objects, all three overloads × eight statuses), `ExecutedResponseTests` (executed wire responses via Kestrel + MVC: status codes, content types, bodies), `MvcConsumer` sample (full matrix, fails visibly) |
| Builder & value copy | `BuilderRegressionTests` (key overwrite, live collections, reflection rules, `GetValueOrDefault` quirk, format failures) |

`ExecutedResponseTests` closes the IR-6 gap: 404 executes as JSON-serialized
`HttpResponseMessage` (with `statusCode`/`reasonPhrase` fields), 500 executes as
`text/plain` flattened messages, `UnAuthorized` executes as 200.

## Developer verification logs

Actual output from the packed candidate on this machine (SDK 11.0.100; runtimes
8.0.34 / 9.0.23 / 10.0.15 / 11.0.0), abridged to the decision-relevant lines:

```text
dotnet build KodElev8.Results.sln -c Release --nologo
  Build succeeded. 0 Warning(s) 0 Error(s)

dotnet test KodElev8.Results.sln -c Release --no-build --nologo
  Passed! - Failed: 0, Passed: 206, Skipped: 0, Total: 206  (per TFM, × 4)

dotnet pack KodElev8.Results.sln -c Release --no-build -o artifacts/packages
  Successfully created package '…/artifacts/packages/KodElev8.Results.1.0.0-rc.1.nupkg'.
  Successfully created package '…/artifacts/packages/KodElev8.Results.AspNetCore.1.0.0-rc.1.nupkg'.

CleanConsoleConsumer (net8.0 … net11.0):
  .NETCoreApp,Version=v8.0 on .NET 8.0.34: Success (20); guard parity, Is messages, exception details and null mapping verified
  .NETCoreApp,Version=v9.0 on .NET 9.0.23: Success (20); … (same, net9.0/net10.0/net11.0 lines analogous)

MvcConsumer (net8.0 … net11.0):
  .NETCoreApp,Version=v8.0 on .NET 8.0.34: ToActionResult matrix verified for all three overloads across all eight statuses
  .NETCoreApp,Version=v9.0 on .NET 9.0.23: … (same, net9.0/net10.0/net11.0 lines analogous)

python3 samples/verify-dependencies.py
  KodElev8.Results.1.0.0-rc.1.nupkg: source 5b4b864612c3d81fdaa94a7aaa45358747917066; packages []; frameworks {}
  KodElev8.Results.AspNetCore.1.0.0-rc.1.nupkg: source 5b4b864612c3d81fdaa94a7aaa45358747917066; packages [('KodElev8.Results', '1.0.0-rc.1')]; frameworks {4 × Microsoft.AspNetCore.App}
  CleanConsoleConsumer net8.0…net11.0: packages KodElev8.Results/1.0.0-rc.1; frameworks Microsoft.NETCore.App
  MvcConsumer net8.0…net11.0: packages KodElev8.Results.AspNetCore/1.0.0-rc.1, KodElev8.Results/1.0.0-rc.1; frameworks Microsoft.AspNetCore.App, Microsoft.NETCore.App

sha256sum artifacts/packages/*.nupkg
  d2d98b6bdfb0fc5647bd78158c94b5131b681aff28edc9c6e99c621afa685270  KodElev8.Results.1.0.0-rc.1.nupkg
  05fdc1568af3a4c5658a49fa53691762a5e6bcb5d96a615e035109407434df56  KodElev8.Results.AspNetCore.1.0.0-rc.1.nupkg
```

## Acceptance criteria checklist

| # | IR-9 acceptance criterion | Evidence |
| --- | --- | --- |
| 1 | Audit existing tests and fill meaningful regression gaps (success/failure, Guard/`Then`/`Is`, messages, exception conversion, fluent vs imperative, async composition, HTTP mappings, edge and negative cases from the agreed contract) | suite grew 128 → 206 tests; scope table above; failures over undocumented behaviors were corrected to the IR-8/IR-6 contract, none assumed |
| 2 | CI restore/build/test/pack for every agreed target with local-feed `PackageReference` consumer validation | `.github/workflows/ci.yml` (SDKs 8–11, warnings-as-errors, tests × 4 TFMs, pack, both samples × 4 TFMs, dependency verification, artifact upload) |
| 3 | Clean console and API consumer samples using `PackageReference` from the local feed that fail visibly | `samples/CleanConsoleConsumer`, `samples/MvcConsumer` (full mapping matrix, `FAIL` + non-zero exit on divergence) |
| 4 | Isolated execution procedure and prerequisites documented | this document |
| 5 | Versioned QA artifacts, SHA-256 and accessible artifact location published | artifact identity table above (local pack output, CI `candidate-packages` artifact, Jira comment) |
| 6 | CI results and executable commands reproducible from the recorded commit | commands above run from the recording commit; byte-reproducibility caveat noted |
| 7 | Package consumer checks detect packaging/dependency defects | `verify-dependencies.py` asserts nuspec dependency groups, framework references, packed DLLs per TFM, exact restored packages and runtimeconfig frameworks per sample/TFM |

## API and breaking-change notes

**None.** IR-9 adds tests, CI, sample and documentation files only. No public type, member,
message, mapping or library behavior changed relative to the IR-6 branch (`d884d8…`); the
library source is byte-identical, so the candidate is `1.0.0-rc.1` without a version bump.
One pre-existing test (`WhenNonIResultValidateFailThenFailure`) previously exercised the
result receiver despite its name; it now exercises the documented raw-value overload.

## Known limitations

Carried from IR-6/IR-8 (unchanged, decisions deferred to the first stable release):

- `UnAuthorized` maps to HTTP 200 on all three overloads (wire-verified now) instead of 401.
- Parameterless `ResultsTo.Updated()`/`Updated<T>()` produce `Deleted`.
- `Validate` (true = violation) and `Is` (true = acceptance) keep opposite polarity.
- The then-only `Is` false path casts a Boolean result and throws `InvalidCastException`
  for non-`bool` target types; composing overloads dereference null receivers.
- `FromException` can leak full exception details into 500 bodies (wire-verified:
  `text/plain` flattened messages).
- No `Guard` type, `IsUnAuthorized`, `Or`/`OrElse` or async composition API exists;
  callbacks run synchronously and `Task` payloads are never awaited.
- CR/LF inside messages throws `FormatException` when a `ToActionResult` overload assigns
  an HTTP reason phrase (pinned in tests).
- `.nupkg` bytes are not byte-stable across pack runs/paths (see the caveat above).
- Trimming and Native AOT remain unverified (IR-8 baseline); `[Serializable]` metadata only.

## Dependency inventory

| Artifact | Dependencies |
| --- | --- |
| `KodElev8.Results` 1.0.0-rc.1 | none (empty dependency groups per TFM; `Microsoft.NETCore.App` implicit) |
| `KodElev8.Results.AspNetCore` 1.0.0-rc.1 | `KodElev8.Results` [1.0.0-rc.1] per TFM; framework reference `Microsoft.AspNetCore.App` per TFM |
| `samples/CleanConsoleConsumer` | restores only `KodElev8.Results/1.0.0-rc.1`; runs on `Microsoft.NETCore.App` |
| `samples/MvcConsumer` | restores only `KodElev8.Results/1.0.0-rc.1` + `KodElev8.Results.AspNetCore/1.0.0-rc.1`; runs on `Microsoft.AspNetCore.App` + `Microsoft.NETCore.App` |
| Test project | project references to both library projects; test-only packages (xunit, Moq, FluentAssertions, coverlet, Test SDK) never flow into the packed candidates |

No persistence, ORM, database driver or `Microsoft.AspNetCore.Mvc` 2.2.0 package dependency
exists in either candidate — the exact property IR-5 extracted and `verify-dependencies.py`
re-asserts per TFM.
