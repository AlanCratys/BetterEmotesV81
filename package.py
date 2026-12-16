"""Build a distribution from an explicit allowlist plus clean MIT Source/. Never copy imported bundles."""
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import hashlib, json, subprocess, sys, tomllib

FORBIDDEN_PARTS = {"LOCAL-TEST-ONLY", "artifacts", "dist", "bin", "obj", ".git", "__pycache__"}
FORBIDDEN_NAMES = {"animatorbundle", "animationsbundle", "HANDOFF.md", "BUILD-V81.md", "PERFORMANCE-V81.md"}
FORBIDDEN_SUFFIXES = (".dll", ".zip", ".pdb", ".log", ".ttf", ".otf", ".ttc")


def collect_source_paths(root: Path) -> list[str]:
    if (root / ".git").exists():
        raw = subprocess.check_output(["git", "ls-files", "-z"], cwd=root).decode("utf-8")
        paths = [p for p in raw.split("\0") if p]
    else:
        paths = sorted(
            p.relative_to(root).as_posix()
            for p in root.rglob("*")
            if p.is_file()
            and not FORBIDDEN_PARTS.intersection(p.relative_to(root).parts)
            and p.name not in FORBIDDEN_NAMES
        )
    # Include new source files in a local preview before they are committed.
    source = {f.relative_to(root).as_posix() for folder in ("BetterEmote", "Tests")
              for f in (root / folder).rglob("*.cs") if not FORBIDDEN_PARTS.intersection(f.relative_to(root).parts)}
    paths = sorted(set(paths) | source)
    for rel in paths:
        if (root / rel).is_symlink() or not (root / rel).resolve().is_relative_to(root):
            raise ValueError(f"Unexpected source link: {rel}")
        if not rel.endswith((".cs", ".csproj", ".sln", ".py", ".md", ".toml")) and rel not in {
            "ModPackage/manifest.json", "LICENSE", ".gitignore", "thunderstore/icon.png"
        }:
            raise ValueError(f"Unexpected source file: {rel}")
        parts = set(Path(rel).parts)
        lower = rel.lower()
        name = Path(rel).name
        if FORBIDDEN_PARTS.intersection(parts) or name in FORBIDDEN_NAMES or lower.endswith(FORBIDDEN_SUFFIXES):
            raise ValueError(f"Forbidden file in Source/: {rel}")
        if "animatorbundle" in lower or "animationsbundle" in lower or "local-test-only" in lower:
            raise ValueError(f"Forbidden asset path in Source/: {rel}")
    return sorted(paths)


root = Path(__file__).resolve().parent
dll = Path(sys.argv[1]).resolve()
manifest = root / "ModPackage/manifest.json"
m = json.loads(manifest.read_text(encoding="utf-8"))
p = tomllib.loads((root / "thunderstore.toml").read_text(encoding="utf-8"))["package"]
assert dll.name == "BetterEmotesV81.dll" and dll.read_bytes()[:2] == b"MZ"
assert p["versionNumber"] == m["version_number"] and p["name"] == m["name"]
assert p["description"] == m["description"] and len(m["description"]) <= 250
assert p["websiteUrl"] == m["website_url"]
assert [k + "-" + v for k, v in p["dependencies"].items()] == m["dependencies"]
assert f'PLUGIN_VERSION = "{p["versionNumber"]}"' in (root / "BetterEmote/PluginInfo.cs").read_text(encoding="utf-8-sig")
assert f'<Version>{p["versionNumber"]}</Version>' in (root / "BetterEmote/BetterEmote.csproj").read_text(encoding="utf-8-sig")

files = {n: root / n for n in ("LICENSE", "NOTICE.md", "README.md", "CHANGELOG.md")}
files["manifest.json"] = manifest
files["icon.png"] = root / "thunderstore/icon.png"
assert files["icon.png"].read_bytes()[16:24] == (256).to_bytes(4, "big") * 2
dll_target = "BepInEx/plugins/BetterEmotesV81/BetterEmotesV81.dll"
files[dll_target] = dll

source_paths = collect_source_paths(root)
for rel in source_paths:
    files[f"Source/{rel}"] = root / rel

out = root / "dist" / f'{p["namespace"]}-{p["name"]}-{p["versionNumber"]}.zip'
out.parent.mkdir(exist_ok=True)
with ZipFile(out, "x") as z:
    for name, path in files.items():
        z.writestr(ZipInfo(name), path.read_bytes(), compress_type=ZIP_DEFLATED)

with ZipFile(out) as z:
    names = z.namelist()
    assert z.testzip() is None and names == list(files)
    assert "Source/BUILD.md" in names and "Source/package.py" in names
    assert [n for n in names if n.lower().endswith(".dll")] == [dll_target]
    assert not any(
        "animatorbundle" in n.lower() or "animationsbundle" in n.lower() or "local-test-only" in n.lower()
        for n in names
    )
    for name, path in files.items():
        assert z.read(name) == path.read_bytes(), name

print(out.name, len(files), hashlib.sha256(out.read_bytes()).hexdigest())
