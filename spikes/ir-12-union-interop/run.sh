#!/usr/bin/env bash
set -euo pipefail

export PATH="$HOME/.local/bin:$HOME/.dotnet:$HOME/.dotnet/tools:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

spike=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo=$(git -C "$spike" rev-parse --show-toplevel)
audited=17192a19848720e6e02fc7b0dc192e8cb8d4b932
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
export NUGET_PACKAGES="$work/cache"

pin_sdk() {
    printf '{"sdk":{"version":"%s","rollForward":"disable","allowPrerelease":false}}\n' "$1" > global.json
    printf '\nSDK %s\n' "$(dotnet --version)"
}

expect_failure() {
    local diagnostic=$1
    shift
    if "$@" > "$work/expected-failure.log" 2>&1; then
        printf 'Expected failure matching %s, but the command succeeded.\n' "$diagnostic" >&2
        return 1
    fi
    if ! rg -m 1 "$diagnostic" "$work/expected-failure.log"; then
        cat "$work/expected-failure.log" >&2
        return 1
    fi
}

mkdir "$work/source" "$work/consumer" "$work/feed"
git -C "$repo" archive "$audited" Results Results.AspNetCore NuGet.Pack.props README.md LICENSE |
    tar -x -C "$work/source"
cp "$spike/"{Proof.csproj,Program.cs,Native.cs} "$work/consumer/"

cd "$work"
pin_sdk 11.0.100
printf 'Packing proof feed from %s\n' "$audited"
dotnet pack source/Results/Results.csproj -c Release -o feed -p:RepositoryCommit="$audited" -warnaserror
dotnet pack source/Results.AspNetCore/Results.AspNetCore.csproj -c Release -o feed -p:RepositoryCommit="$audited" -warnaserror
printf '<configuration><packageSources><clear/><add key="proof" value="../feed"/></packageSources></configuration>\n' > consumer/NuGet.Config

cd "$work/consumer"
for entry in '8.0.428 net8.0' '9.0.321 net9.0' '10.0.404 net10.0' '11.0.100 net11.0'; do
    read -r sdk tfm <<< "$entry"
    pin_sdk "$sdk"
    rm -rf bin obj
    dotnet build Proof.csproj -c Release -p:SpikeTarget="$tfm" -warnaserror
    dotnet run --project Proof.csproj -c Release --no-build --framework "$tfm"
    if [[ "$tfm" != net11.0 ]]; then
        printf 'Native syntax on %s, TFM default\n' "$tfm"
        expect_failure 'Native\.cs.*error CS8803' dotnet build Proof.csproj -c Release --no-restore \
            -p:SpikeTarget="$tfm" -p:NativeUnion=true -warnaserror
    fi
    if [[ "$tfm" == net10.0 ]]; then
        printf 'Native syntax on SDK 10 with LangVersion=preview\n'
        expect_failure 'error CS0518.*IUnion' dotnet build Proof.csproj -c Release --no-restore \
            -p:SpikeTarget="$tfm" -p:NativeUnion=true -p:LangVersion=preview -warnaserror
    fi
done

printf '\nNative syntax on SDK 11 and net11.0, TFM default\n'
dotnet build Proof.csproj -c Release --no-restore -p:NativeUnion=true -warnaserror
dotnet run --project Proof.csproj -c Release --no-build
printf '\nDeliberately omit Invalid<T> from the native switch\n'
expect_failure 'error CS8509.*Invalid' dotnet build Proof.csproj -c Release --no-restore \
    -p:NativeUnion=true -p:OmitCase=true -warnaserror

printf '\nNative syntax on SDK 11 targeting net10.0\n'
dotnet restore Proof.csproj -p:SpikeTarget=net10.0
expect_failure 'Native\.cs.*error CS8803' dotnet build Proof.csproj -c Release --no-restore \
    -p:SpikeTarget=net10.0 -p:NativeUnion=true -warnaserror
expect_failure 'error CS0656.*UnionAttribute' dotnet build Proof.csproj -c Release --no-restore \
    -p:SpikeTarget=net10.0 -p:NativeUnion=true -p:LangVersion=15.0 -warnaserror

mkdir core-only
cat > core-only/CoreOnly.csproj <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="KodElev8.Results" Version="[1.0.0-rc.1]" />
  </ItemGroup>
</Project>
XML

for tfm in net6.0 net7.0; do
    printf '\nPackage compatibility below the asset floor, %s\n' "$tfm"
    expect_failure 'error NU1202: Package KodElev8.Results.AspNetCore' dotnet restore Proof.csproj \
        -p:SpikeTarget="$tfm" -p:CheckEolTargetFramework=false --source "$work/feed" \
        --source https://api.nuget.org/v3/index.json
    expect_failure 'error NU1202: Package KodElev8.Results ' dotnet restore core-only/CoreOnly.csproj \
        -p:TargetFramework="$tfm" -p:CheckEolTargetFramework=false --source "$work/feed" \
        --source https://api.nuget.org/v3/index.json
done
