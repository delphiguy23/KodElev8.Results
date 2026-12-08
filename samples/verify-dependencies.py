"""Check the packed and restored dependency graphs after running both samples."""

import json
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
FRAMEWORKS = ("net8.0", "net9.0", "net10.0", "net11.0")
VERSION = "2.0.0-rc.1"
CORE = "KodElev8.Results"
MVC = "KodElev8.Results.AspNetCore"
DOTNET = "Microsoft.NETCore.App"
ASPNET = "Microsoft.AspNetCore.App"


def groups(metadata, path, attribute):
    return {
        group.attrib["targetFramework"]: [item.attrib[attribute] for item in group]
        for group in metadata.findall(f"{{*}}{path}/{{*}}group")
    }


for package_id, assembly in ((CORE, "Results"), (MVC, "Results.AspNetCore")):
    package = ROOT / "artifacts/packages" / f"{package_id}.{VERSION}.nupkg"
    with ZipFile(package) as archive:
        metadata = ElementTree.fromstring(archive.read(f"{package_id}.nuspec")).find("{*}metadata")
        dependencies = [(CORE, VERSION)] if package_id == MVC else []
        assert [
            (node.attrib["id"], node.attrib["version"])
            for node in metadata.findall("{*}dependencies/{*}group/{*}dependency")
        ] == dependencies * len(FRAMEWORKS), package_id
        assert groups(metadata, "dependencies", "id") == {
            tfm: [dependency[0] for dependency in dependencies] for tfm in FRAMEWORKS
        }, package_id
        expected_frameworks = {tfm: [ASPNET] for tfm in FRAMEWORKS} if package_id == MVC else {}
        assert groups(metadata, "frameworkReferences", "name") == expected_frameworks, package_id
        assert {"README.md", "LICENSE"}.issubset(archive.namelist()), package_id
        assert {name for name in archive.namelist() if name.endswith(".dll")} == {
            f"lib/{tfm}/{assembly}.dll" for tfm in FRAMEWORKS
        }, package_id
        commit = metadata.find("{*}repository").attrib["commit"]
        print(f"{package.name}: source {commit}; packages {dependencies}; frameworks {expected_frameworks}")


for sample, packages, frameworks in (
    ("CleanConsoleConsumer", {CORE: "Results"}, {DOTNET}),
    ("MvcConsumer", {CORE: "Results", MVC: "Results.AspNetCore"}, {DOTNET, ASPNET}),
):
    directory = ROOT / "samples" / sample
    assets = json.loads((directory / "obj/project.assets.json").read_text())
    assert set(assets["targets"]) == set(FRAMEWORKS), sample
    for tfm in FRAMEWORKS:
        target = assets["targets"][tfm]
        context = f"{sample} {tfm}"
        assert set(target) == {f"{package}/{VERSION}" for package in packages}, context
        for package, assembly in packages.items():
            node = target[f"{package}/{VERSION}"]
            assert node["type"] == "package", context
            for asset_kind in ("compile", "runtime"):
                assert set(node[asset_kind]) == {f"lib/{tfm}/{assembly}.dll"}, context

        runtimeconfig = directory / "bin/Release" / tfm / f"{sample}.runtimeconfig.json"
        options = json.loads(runtimeconfig.read_text())["runtimeOptions"]
        selected_frameworks = options["frameworks"] if "frameworks" in options else [options["framework"]]
        assert {framework["name"] for framework in selected_frameworks} == frameworks, context
        print(f"{context}: packages {', '.join(sorted(target))}; frameworks {', '.join(sorted(frameworks))}")
