# IR-6 Guard, message, exception and HTTP mapping verification

## Scope and method

IR-6 verifies the guard-style API surface, its messages, exception details and the
`ToActionResult` HTTP mappings against the [IR-8 baseline](ir-8-api-baseline.md) and
the IR-5 package extraction (branch `feat/ir-5-nuget-extraction`, PR #2). The library
has no `Guard` type or method: the existing guard mechanisms are `Validate`
(two overloads), the three `Is` overloads, `OnNotFound`, and the status predicates.
This review changes **no public API and no library behavior**; every observed behavior
is either accepted below or listed as a known limitation. The evidence is the test
suite added in this branch and the package-reference sample verification.

| Verification surface | Test coverage |
| --- | --- |
| Guard naming and overload binding (`string` argument binds to the message overload, `object` to the value overload) | `GuardSemanticsTests` |
| `Is` guard outcomes, exact messages, identity retention, callback counts, branch selection | `GuardSemanticsTests` |
| `Validate` violation/pass rules, metadata reset, chaining short-circuit | `GuardSemanticsTests` |
| Status predicates and `IsNotFoundOrBadRequest` membership | `GuardSemanticsTests` |
| Message ordering (`PrependMessage`, `WithMessage`, `WithMessageFormat`, collections), `ToMultiLine`, `Flatten` | `GuardSemanticsTests` |
| Exception details (`FromException` message order and status preservation) | `GuardSemanticsTests` |
| Payload and metadata propagation (`FromResults`, `Something`) | `GuardSemanticsTests` |
| All three `ToActionResult` overloads across all eight statuses | `HttpMappingTests` |
| Fluent vs conventional parity, including HTTP output equality | `GuardParityTests`, `CleanConsoleConsumer` sample |

## Guard semantics (accepted)

| Guard | Rule | Failure message(s) | Fresh result? |
| --- | --- | --- | --- |
| `Is(predicate)` | `true` accepts; non-success receivers pass through unchanged | `Value is null`, `Predicate results to false` | Pass returns the **same instance**; failure returns a fresh `Failure` |
| `Is(condition, then)` | Evaluates the condition regardless of status | none (bool payload path) | `true` returns `then`'s result; `false` returns a successful Boolean result and casts it — throws `InvalidCastException` when the target type is not `bool` |
| `Is(condition, then, else)` | Only exact `Success` evaluates condition plus exactly one branch | destination status retained | Non-success produces a fresh `Failure` populated by `FromResults` (messages copied) |
| `Validate(predicate, message)` on `IResults<T>` | **`true` means violation** (opposite of `Is`) | the supplied message | Violation and pass both return fresh results and drop prior messages/keys |
| `Validate(predicate, message)` on `T` | Same rule for raw values | the supplied message | Fresh result |
| `OnNotFound(func)` | Invokes the fallback exactly once for `NotFound` | fallback's own | Returns the fallback instance, otherwise the original reference |

The `Is`/`Validate` polarity difference is intentional for this release: both rules are
long-standing public behavior, and changing either is a behavioral breaking change.
Chained `Validate` stops at the first violation; later guards are not evaluated.

## Fluent vs conventional parity

Every guard failure mode is reproducible with a plain builder, and both forms produce
identical state and identical HTTP output:

| Guard outcome | Conventional equivalent | Verified equal |
| --- | --- | --- |
| `Validate` violation | `ResultsTo.Failure<T>().WithMessage(message)` | status, messages, `ToString`, `ToMultiLine`, `ToActionResult` type/status/body |
| `Is` null success value | `ResultsTo.Failure<T>().WithMessage("Value is null")` | same set |
| `Is` predicate rejection | `ResultsTo.Failure<T>().WithMessage("Predicate results to false")` | same set |
| `FromException(ex)` | `WithMessage(ex.Message).WithMessage(ex.ToString())` | messages, 500 body |
| `Something(null)` | `ResultsTo.NotFound<T>()` | status, 404 payload status |
| `Then` on non-success | `ResultsTo.Failure<T2>().FromResults(source)` | status, messages |

## Exception details (accepted)

`FromException` appends `exception.Message` then `exception.ToString()`, in that order,
and preserves the destination status and value. It does **not** set `Failure` by itself;
callers are expected to start from a `Failure` builder. The full `ToString()` output,
including stack trace, therefore reaches the 500 response body through `Flatten`. This
is accepted for the release candidate and revisited before the first stable release.

## HTTP mapping matrix (pinned, no deltas)

`ToActionResult` mappings verified on the returned MVC objects for all eight statuses.
Reason phrases quoted for `NotFound`/`Failure` come from `ToMultiLine(";")`, which
appends the delimiter after every message **including the last**.

| Status | Generic overload | Non-generic overload | Generic + explicit payload |
| --- | --- | --- | --- |
| `Success` | `OkObjectResult(value)` 200; null value → `OkResult` 200 | `ObjectResult(Keys)` (no explicit status) for any non-null keys dictionary; null keys → `ObjectResult(HttpResponseMessage)` with 200 | `OkObjectResult(value)` 200; null payload → `OkResult` 200 |
| `Created` | `CreatedResult("", value)` 201 | `ObjectResult(null)` 201 | `ObjectResult(null)` 201 |
| `Updated` | `AcceptedResult` 202 | `ObjectResult(null)` 202 | `ObjectResult(null)` 202 |
| `Deleted` | `NoContentResult` 204 | `ObjectResult(null)` 204 | `ObjectResult(null)` 204 |
| `NotFound` | `NotFoundObjectResult(HttpResponseMessage)` 404; payload `ReasonPhrase` is `"m1;m2;"` with messages, otherwise the default reason phrase (`"Not Found"`) | same | same |
| `UnAuthorized` | `OkResult` 200 (fall-through) | same | same |
| `Failure` | `ObjectResult(Flatten(messages))` 500 | same | same |
| `BadRequest` | `ObjectResult(result.Value)` 400 | `ObjectResult(null)` 400 | `ObjectResult(null)` 400 |

Two behaviors confirmed while pinning the matrix:

- `HttpResponseMessage.ReasonPhrase` synthesizes the platform default phrase
  (`"Not Found"`) when unset, so a messageless 404 still reports a default reason phrase.
- `Created` differs across overloads: the generic overload returns `CreatedResult`
  while the non-generic and explicit-payload overloads return `ObjectResult(null)` 201.

## Intentional baseline deltas

**None.** No public API, message, exception detail or HTTP mapping changed in IR-6.
The only source changes are new tests, this document, and the extended clean sample
verification. The packed `1.0.0-rc.1` packages from this branch are byte-identical to
the IR-5 artifacts (deterministic build, unchanged library source).

## Known limitations and deferred decisions

Recorded for the first-release decision (out of scope for IR-6 per the IR-8 baseline):

- `UnAuthorized` maps to 200 on all three overloads instead of 401. Changing it is a
  behavioral breaking change and needs its own reviewed decision.
- Parameterless `ResultsTo.Updated()`/`Updated<T>()` factories produce `Deleted`.
- `Validate` (true = violation) and `Is` (true = acceptance) use opposite polarity;
  unifying them breaks callers.
- The then-only `Is` false path returns a Boolean result and throws `InvalidCastException`
  for non-`bool` target types.
- `Validate` drops prior messages and keys on both outcomes.
- `FromException` does not set `Failure` and can leak full exception details to HTTP
  500 bodies.
- No `Guard`, `IsUnAuthorized`, `Or`/`OrElse` or async composition API exists; adding
  any of them belongs to the first-release API decision, not this verification.
- HTTP assertions cover returned MVC objects, not executed responses; wire-level
  serialization, content type and trimming behavior remain IR-9/IR-10 concerns.
