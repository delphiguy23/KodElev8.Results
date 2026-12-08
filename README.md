# KodElev8.Results

Result contracts, builders, validation, and fluent composition for .NET 8, 9, 10, and 11.

## Installation

Install the prerelease package from NuGet.org:

```bash
dotnet add package KodElev8.Results --version 2.0.0-rc.1
# or with --prerelease to select the latest prerelease
dotnet add package KodElev8.Results --prerelease
```

Or add the package reference directly to your project file:

```xml
<ItemGroup>
    <PackageReference Include="KodElev8.Results" Version="2.0.0-rc.1" />
</ItemGroup>
```

## Usage

```csharp
using Results.Extension;

var result = 10.ToResults()
    .Validate(value => value >= 15, "Value must be less than 15")
    .Then(value => value * 2);

if (result.IsSuccess())
{
    Console.WriteLine(result.Value); // 20
}
```

The `Validate` predicate returns true when the value violates the rule.

## ASP.NET Core MVC

Add the optional adapter to projects that call `ToActionResult`. The adapter brings in the core package and the `Microsoft.AspNetCore.App` shared framework.

```bash
dotnet add package KodElev8.Results.AspNetCore --version 2.0.0-rc.1
```

```xml
<ItemGroup>
    <PackageReference Include="KodElev8.Results.AspNetCore" Version="2.0.0-rc.1" />
</ItemGroup>
```

```csharp
using Results;

var actionResult = ResultsTo.Success(10).ToActionResult();
```

## Release Notes & Breaking Changes (`1.0.0` → `2.0.0-rc.1`)

- **Breaking change (package split):** Extracted the three `ToActionResult` MVC extension methods out of `KodElev8.Results` (`Results.dll`) into the optional `KodElev8.Results.AspNetCore` (`Results.AspNetCore.dll`) package, and removed the legacy `Microsoft.AspNetCore.Mvc` `2.2.0` dependency from the core package.
- **Migration from `1.0.0` (or the original source project):** Replace your `KodElev8.Results` `1.0.0` reference with `2.0.0-rc.1`. Projects calling `ToActionResult` must also add `KodElev8.Results.AspNetCore` `2.0.0-rc.1` and rebuild. All three `ToActionResult` overloads keep their exact signatures and `Results` namespace; the core assembly remains `Results.dll`.
- **Multi-targeting & zero core dependencies:** Both packages now target `net8.0`, `net9.0`, `net10.0`, and `net11.0`. `KodElev8.Results` has zero NuGet dependencies (implicit `Microsoft.NETCore.App` only).
- **Known limitations carried into `2.0.0-rc.1`:** `UnAuthorized` maps to HTTP 200; parameterless `ResultsTo.Updated()` produces `Deleted`; `Validate` (`true` = violation) and `Is` (`true` = acceptance) retain opposite polarity; `FromException` includes `exception.ToString()` in HTTP 500 bodies; trimming and Native AOT remain unverified. See [docs/ir-6-guard-semantics.md](docs/ir-6-guard-semantics.md) and [docs/ir-8-api-baseline.md](docs/ir-8-api-baseline.md) for full details.

## Build and verify

Use the .NET 11 SDK with .NET 8, 9, 10, and 11 runtimes installed. The dependency check uses Python 3. The MVC sample also uses the matching ASP.NET Core runtimes. Run the following from the repository root.

```bash
dotnet restore KodElev8.Results.sln --nologo
dotnet build KodElev8.Results.sln -c Release --no-restore --nologo -p:ContinuousIntegrationBuild=true
dotnet test KodElev8.Results.sln -c Release --no-build --no-restore --nologo
dotnet pack Results/Results.csproj -c Release --no-build --no-restore --nologo -p:ContinuousIntegrationBuild=true -o artifacts/packages
dotnet pack Results.AspNetCore/Results.AspNetCore.csproj -c Release --no-build --no-restore --nologo -p:ContinuousIntegrationBuild=true -o artifacts/packages

export NUGET_PACKAGES="$(mktemp -d)"
for sample in CleanConsoleConsumer MvcConsumer; do
    project="samples/$sample/$sample.csproj"
    dotnet restore "$project" --configfile samples/NuGet.Config --nologo || exit 1
    for framework in net8.0 net9.0 net10.0 net11.0; do
        dotnet run --project "$project" -c Release -f "$framework" --no-restore || exit 1
    done
done
unset NUGET_PACKAGES
python3 samples/verify-dependencies.py
sha256sum artifacts/packages/*.nupkg
```

The console sample prints `Success (20)` and the MVC sample verifies all three overloads. Both report the selected framework and runtime.

## License

This project is licensed under the MIT License. See the `LICENSE` file for more details.
