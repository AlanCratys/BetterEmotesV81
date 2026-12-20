"""Build a distribution from an explicit allowlist for the runtime ZIP. Never copy imported bundles."""
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import hashlib, json, sys, tomllib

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

gallery_url = p["websiteUrl"].replace("https://github.com/", "https://raw.githubusercontent.com/") + f'/v{p["versionNumber"]}/docs/showcase/'
store_readme = (root / "README.md").read_bytes().replace(b"](docs/showcase/", b"](" + gallery_url.encode())

out = root / "dist" / f'{p["namespace"]}-{p["name"]}-{p["versionNumber"]}.zip'
out.parent.mkdir(exist_ok=True)
with ZipFile(out, "x") as z:
    for name, path in files.items():
        data = store_readme if name == "README.md" else path.read_bytes()
        z.writestr(ZipInfo(name), data, compress_type=ZIP_DEFLATED)

with ZipFile(out) as z:
    names = z.namelist()
    assert z.testzip() is None and names == list(files)
    assert [n for n in names if n.lower().endswith(".dll")] == [dll_target]
    assert not any(
        "animatorbundle" in n.lower() or "animationsbundle" in n.lower() or "local-test-only" in n.lower()
        for n in names
    )
    for name, path in files.items():
        expected = store_readme if name == "README.md" else path.read_bytes()
        assert z.read(name) == expected, name

print(out.name, len(files), hashlib.sha256(out.read_bytes()).hexdigest())
