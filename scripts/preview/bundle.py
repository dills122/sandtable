"""Pack and check the self-contained Technical Preview. Run via scripts/{package,check}-preview.sh."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RIDS = ("osx-arm64", "osx-x64", "linux-x64", "win-x64")
UI = "app/maproom-client/browser/"
LICENSES = ROOT / "src/Cna.Maproom/projects/field-atlas/licenses"


def launcher(rid):
    if rid == "win-x64":
        return "Play.bat"
    return "Play.command" if rid.startswith("osx-") else "Play.sh"


def disclaimer():
    readme = (ROOT / "README.md").read_text()
    sections = []
    for name in ("DISCLAIMER", "IP and non-affiliation"):
        section = readme.split("## " + name + "\n", 1)[1].split("\n## ", 1)[0].strip()
        sections.append(section if name == "DISCLAIMER" else section.split("\n\n", 1)[0])
    return "\n\n".join(sections).encode() + b"\n"


def required(rid):
    return {
        "NOTICE": (ROOT / "NOTICE").read_bytes(),
        "LICENSE": (ROOT / "LICENSE").read_bytes(),
        "DISCLAIMER.txt": disclaimer(),
        "README-PLAY.txt": (HERE / "README-PLAY.txt").read_bytes(),
        **{"app/" + name: (ROOT / "src/Cna.OrleansHost" / name).read_bytes()
           for name in ("appsettings.json", "appsettings.Development.json")},
        launcher(rid): ((HERE / "Play.bat").read_text().replace("\n", "\r\n").encode()
                        if rid == "win-x64" else (HERE / "Play.sh").read_bytes()),
        **{UI + "notices/" + name + ".txt": (ROOT / name).read_bytes() for name in ("NOTICE", "LICENSE")},
        **{UI + "notices/" + path.name: path.read_bytes() for path in LICENSES.glob("*.txt")},
    }


def host_files(rid):
    sqlite = "e_sqlite3.dll" if rid == "win-x64" else "libe_sqlite3." + ("dylib" if rid.startswith("osx") else "so")
    return {apphost(rid), "app/appsettings.json", "app/appsettings.Development.json", "app/" + sqlite}


def apphost(rid):
    return "app/Cna.OrleansHost.exe" if rid == "win-x64" else "app/Cna.OrleansHost"


def inspect(zipfile, rid):
    exact = required(rid)
    names = set(zipfile.namelist())
    if len(names) != len(zipfile.infolist()):
        raise ValueError("Duplicate archive member")
    expected = set(exact) | host_files(rid) | {UI + "index.html", UI + "notices/3rdpartylicenses.txt"}
    for name in expected - names:
        raise ValueError(f"Missing required member: {name}")
    fonts = r"media/(?:ibm-plex-sans|newsreader)-latin-(?:400|500|600)-normal-[A-Z0-9]+\.woff2?"
    generated = re.compile(re.escape(UI) + r"(?:main-[A-Z0-9]+\.js|styles-[A-Z0-9]+\.css|" + fonts + ")")
    for pattern in (r"main-[A-Z0-9]+\.js", r"styles-[A-Z0-9]+\.css", fonts):
        if not any(re.fullmatch(re.escape(UI) + pattern, name) for name in names):
            raise ValueError(f"Missing required browser asset: {pattern}")
    for info in zipfile.infolist():
        name = info.filename
        if name not in expected and not generated.fullmatch(name):
            raise ValueError(f"Unexpected archive member: {name}")
        if not stat.S_ISREG(info.external_attr >> 16) or info.file_size == 0:
            raise ValueError(f"Expected a nonempty regular file: {name}")
        expected_mode = 0o755 if name in {launcher(rid), apphost(rid)} else 0o644
        if stat.S_IMODE(info.external_attr >> 16) != expected_mode:
            raise ValueError(f"Incorrect file permissions: {name}")
        if name in exact and zipfile.read(info) != exact[name]:
            raise ValueError(f"Required content differs: {name}")
    # Single-file compression stays disabled. Compare payload bytes inside the apphost,
    # not strings naming fixtures in error messages or source paths.
    fixture = ROOT / "docs/specs/fixtures/combat-content-v7.canonical.json"
    if fixture.read_bytes() in zipfile.read(apphost(rid)):
        raise ValueError("Core contains the excluded docs/specs fixture")
    bad = zipfile.testzip()
    if bad:
        raise ValueError(f"CRC mismatch: {bad}")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def check_maproom_inputs(maproom):
    # The Angular metafile also covers assets inlined into generated JS and CSS.
    inputs = json.loads((maproom / "browser-stats.json").read_text())["inputs"]
    if not inputs:
        raise ValueError("Empty Angular build input inventory")
    for name in inputs:
        path = Path(name)
        if ({"public", "fixtures", "docs"} & set(path.parts)
                or path.suffix.lower() in {".png", ".jpg", ".jpeg", ".svg", ".gif", ".webp", ".pdf", ".ico"}
                or (path.suffix == ".json" and "node_modules" not in path.parts)):
            raise ValueError(f"Unexpected Maproom build input: {name}")


def pack(rid, publish, maproom):
    if rid not in RIDS:
        raise ValueError("Unknown RID")
    check_maproom_inputs(maproom)
    target = ROOT / "dist" / f"Sandtable-{rid}.zip"
    files = required(rid)
    for name in host_files(rid):
        files[name] = publish / name.removeprefix("app/")
    for path in (maproom / "browser").rglob("*"):
        if path.is_symlink():
            raise ValueError(f"Unexpected symlink: {path.name}")
        if path.is_file():
            files[UI + path.relative_to(maproom / "browser").as_posix()] = path
    files[UI + "notices/3rdpartylicenses.txt"] = maproom / "3rdpartylicenses.txt"
    with tempfile.TemporaryDirectory(dir=target.parent) as tmp:
        archive = Path(tmp) / target.name
        with ZipFile(archive, "w") as output:
            for name, source in sorted(files.items()):
                info = ZipInfo(name, (1980, 1, 1, 0, 0, 0))
                info.create_system = 3
                mode = 0o755 if name in {launcher(rid), apphost(rid)} else 0o644
                info.external_attr = (stat.S_IFREG | mode) << 16
                info.compress_type = ZIP_DEFLATED
                if isinstance(source, bytes):
                    output.writestr(info, source)
                else:
                    with source.open("rb") as data, output.open(info, "w") as dest:
                        shutil.copyfileobj(data, dest)
        with ZipFile(archive) as bundle:
            inspect(bundle, rid)
        sums = Path(tmp) / (target.name + ".sha256")
        sums.write_text(f"{digest(archive)}  {target.name}\n")
        archive.replace(target)
        sums.replace(target.parent / sums.name)
    print(f"Created {target.name} ({target.stat().st_size:,} bytes)", flush=True)


def check(archive, native, work):
    rid = archive.stem.removeprefix("Sandtable-")
    if rid not in RIDS or archive.name != f"Sandtable-{rid}.zip":
        raise ValueError(f"Unknown archive: {archive}")
    if archive.with_suffix(".zip.sha256").read_text() != f"{digest(archive)}  {archive.name}\n":
        raise ValueError("SHA-256 mismatch")
    with ZipFile(archive) as bundle:
        inspect(bundle, rid)
        size = sum(member.file_size for member in bundle.infolist())
        print(f"{rid}: archive {archive.stat().st_size:,}, installed {size:,} bytes", flush=True)
        if rid != native:
            return
        target = work / f"Extracted Sandtable {rid}"
        for member in bundle.infolist():
            dest = Path(bundle.extract(member, target))
            dest.chmod(stat.S_IMODE(member.external_attr >> 16))
    subprocess.run([sys.executable, ROOT / "scripts/test-embedded-play.py",
                    "--launcher", target / launcher(rid)], check=True)


if __name__ == "__main__":
    action, first, second, third = sys.argv[1:]
    if action == "pack":
        pack(first, Path(second), Path(third))
    elif action == "check":
        check(Path(first), second, Path(third))
    else:
        raise SystemExit("Expected pack or check")
