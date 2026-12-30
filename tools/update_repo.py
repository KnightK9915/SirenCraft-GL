"""Build the public Dalamud index from GitHub's latest stable GL release."""
import hashlib
import io
import json
import re
import subprocess
from datetime import datetime
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile

REPO = "KnightK9915/SirenCraft-GL"
INDEX = Path(__file__).resolve().parents[1] / "repo.json"


def version(value):
    if not re.fullmatch(r"[0-9]+(?:\.[0-9]+){3}", value):
        raise ValueError(f"Invalid assembly version: {value}")
    return tuple(map(int, value.split(".")))


def build_entry(release):
    tag = release["tag_name"]
    if release["draft"] or release["prerelease"] or not tag.startswith("gl-v"):
        raise ValueError("Expected a stable gl-v release")
    number = tag[4:]
    version(number)
    name = f"SirenCraft-GL-{number}.zip"
    asset, = (a for a in release["assets"] if a["name"] == name)
    url = f"https://github.com/{REPO}/releases/download/{tag}/{name}"
    if asset["browser_download_url"] != url:
        raise ValueError("Unexpected release URL")
    with urlopen(url, timeout=60) as response:
        package = response.read()
    if "sha256:" + hashlib.sha256(package).hexdigest() != asset["digest"]:
        raise ValueError("GitHub asset digest mismatch")
    with ZipFile(io.BytesIO(package)) as archive:
        required = {"SirenCraft.dll", "SirenCraft.json", "SirenCraft.Core.dll",
                    "SirenCraft.Solver.dll", "data/recipes.tsv", "data/solver/expert.net",
                    "data/missions.tsv", "images/icon.png"}
        if required.difference(archive.namelist()) or archive.testzip() is not None:
            raise ValueError("Incomplete or damaged release")
        manifest = json.loads(archive.read("SirenCraft.json"))
        icon = archive.read("images/icon.png")
    if (manifest["InternalName"] != "SirenCraft" or manifest["Name"] != "SirenCraft-GL"
            or manifest["AssemblyVersion"] != number or not manifest["DalamudApiLevel"]):
        raise ValueError("Unexpected plugin identity, version or API level")
    # Allow listing copy edits without replacing a published ZIP.
    listing = json.loads((INDEX.parent / "plugin/SirenCraft.Plugin/SirenCraft.json").read_bytes())
    # Keep the published copy when the development branch moves ahead of the release.
    if listing["AssemblyVersion"] != number and INDEX.exists():
        listing, = json.loads(INDEX.read_bytes())
    if listing["AssemblyVersion"] == number:
        for key in ("Punchline", "Description"):
            manifest[key] = listing[key]
    icon_url = f"https://raw.githubusercontent.com/{REPO}/{tag}/plugin/icon.png"
    with urlopen(icon_url, timeout=30) as response:
        if response.read() != icon:
            raise ValueError("The tagged icon differs from the release")
    published = datetime.fromisoformat(release["published_at"].replace("Z", "+00:00"))
    return {
        **manifest,
        "IsHide": False,
        "IsTestingExclusive": False,
        "IconUrl": icon_url,
        "DownloadLinkInstall": url,
        "DownloadLinkUpdate": url,
        "LastUpdate": int(published.timestamp()),
    }


def main():
    release = json.loads(subprocess.check_output(["gh", "api", f"repos/{REPO}/releases/latest"]))
    entry = build_entry(release)
    if INDEX.exists():
        previous, = json.loads(INDEX.read_bytes())
        if version(entry["AssemblyVersion"]) < version(previous["AssemblyVersion"]):
            raise ValueError("Refusing to downgrade the stable index")
    INDEX.write_text(json.dumps([entry], ensure_ascii=False, indent=2) + "\n",
                     encoding="utf-8", newline="\n")
    print("Verified", entry["Name"], entry["AssemblyVersion"], entry["DownloadLinkInstall"])


if __name__ == "__main__":
    main()
