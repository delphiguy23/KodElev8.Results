# KodElev8.Results

Result contracts, builders, validation, and fluent composition for .NET 8, 9, 10, and 11.

## Installation

Add this reference to your project. For the release candidate, restore using a local feed containing the packed packages.

```xml
<ItemGroup>
    <PackageReference Include="KodElev8.Results" Version="1.0.0-rc.1" />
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

```xml
<ItemGroup>
    <PackageReference Include="KodElev8.Results.AspNetCore" Version="1.0.0-rc.1" />
</ItemGroup>
```

```csharp
using Results;

var actionResult = ResultsTo.Success(10).ToActionResult();
```

When migrating from the original source project, replace the project reference with the package reference and rebuild MVC callers. All three `ToActionResult` overloads keep their signatures and `Results` namespace. They now live in `Results.AspNetCore.dll`. The core assembly remains `Results.dll`.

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
