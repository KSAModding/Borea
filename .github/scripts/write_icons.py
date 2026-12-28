#!/usr/bin/env python3
"""Writes src/Borea.UI/Icons/IconData.g.cs from Phosphor's own icon files.

The list of icons is src/Borea.UI/Icons/Icons.txt: the weights the app draws, then one Phosphor name
per line, as Phosphor writes it in PascalCase (MagnifyingGlass). Every listed icon is written in every
listed weight. The icons come from Phosphor's package @phosphor-icons/core at the version and hash
pinned here, and are read only after the hash matches. Each icon is Phosphor's filled shape on its
256 grid, its path data copied as Phosphor writes it. Run it by hand when the list or the version
changes; the build does not run it.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import io
import re
import sys
import tarfile
import urllib.request
from dataclasses import dataclass
from pathlib import Path

VERSION = "2.1.1"
TARBALL = f"https://registry.npmjs.org/@phosphor-icons/core/-/core-{VERSION}.tgz"
INTEGRITY = "sha512-v4ARvrip4qBCImOE5rmPUylOEK4iiED9ZyKjcvzuezqMaiRASCHKcRIuvvxL/twvLpkfnEODCOJp5dM4eZilxQ=="
# Phosphor's weights, as its package names them; duotone draws two shapes and is not supported
WEIGHTS = ("regular", "thin", "light", "bold", "fill")

REPOSITORY = Path(__file__).resolve().parents[2]
LIST = REPOSITORY / "src" / "Borea.UI" / "Icons" / "Icons.txt"
OUTPUT = REPOSITORY / "src" / "Borea.UI" / "Icons" / "IconData.g.cs"
CATALOG = "package/dist/index.mjs"

PASCAL_NAME = re.compile(r"[A-Z][A-Za-z0-9]*")
# one entry of the package's catalog: its file name, then the name in PascalCase
CATALOG_ENTRY = re.compile(r'\bname:\s*"([a-z0-9-]+)",\s*pascal_name:\s*"([A-Za-z0-9]+)"')


class IconError(Exception):
    """A reason why IconData.g.cs cannot be written."""


@dataclass(frozen=True)
class IconList:
    """The list: the weights in its order, the first the default, and the icons in its order."""

    weights: tuple[str, ...]
    names: tuple[str, ...]


def read_list(text: str) -> IconList:
    """The weights and icons of the list. A # starts a comment."""
    weights: tuple[str, ...] = ()
    names: list[str] = []
    for number, line in enumerate(text.splitlines(), start=1):
        words = line.split("#", 1)[0].split()
        if not words:
            continue
        if words[0] == "Weights:":
            if weights:
                raise IconError(f"Icons.txt line {number}: the weights are listed twice")
            weights = tuple(read_weight(word, number) for word in words[1:])
            if not weights:
                raise IconError(f"Icons.txt line {number}: no weight follows Weights:")
            if len(set(weights)) != len(weights):
                raise IconError(f"Icons.txt line {number}: a weight is listed twice")
            continue
        if len(words) != 1 or not PASCAL_NAME.fullmatch(words[0]):
            raise IconError(f"Icons.txt line {number}: expected one Phosphor name such as ArrowLeft, got {line.strip()!r}")
        if words[0] in names:
            raise IconError(f"Icons.txt line {number}: {words[0]} is listed twice")
        names.append(words[0])
    if not weights:
        raise IconError("Icons.txt lists no weights (a line such as Weights: Regular Bold)")
    if not names:
        raise IconError("Icons.txt lists no icon")
    return IconList(weights, tuple(names))


def read_weight(word: str, number: int) -> str:
    """A weight of the list, written as in C# (Regular), as the package names it (regular)."""
    weight = word.lower()
    if weight not in WEIGHTS or word != weight.capitalize():
        raise IconError(f"Icons.txt line {number}: {word!r} is not one of {', '.join(w.capitalize() for w in WEIGHTS)}")
    return weight


def member(file_name: str, weight: str) -> str:
    """The file of an icon in a weight inside the package."""
    suffix = "" if weight == "regular" else f"-{weight}"
    return f"package/assets/{weight}/{file_name}{suffix}.svg"


def check_integrity(data: bytes, integrity: str = INTEGRITY) -> None:
    """Fails unless the package's bytes have the pinned sha512, in npm's integrity form."""
    algorithm, _, expected = integrity.partition("-")
    actual = base64.b64encode(hashlib.new(algorithm, data).digest()).decode("ascii")
    if actual != expected:
        raise IconError(f"the package does not match its pinned hash: {algorithm}-{actual}")


def package_files(data: bytes) -> dict[str, str]:
    """The SVG files and the catalog of the package, by their path inside it."""
    files: dict[str, str] = {}
    with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
        for entry in archive.getmembers():
            if entry.isfile() and (entry.name.endswith(".svg") or entry.name == CATALOG):
                stream = archive.extractfile(entry)
                if stream is not None:
                    files[entry.name] = stream.read().decode("utf-8")
    return files


def file_names(catalog: str) -> dict[str, str]:
    """Each icon's file name by its PascalCase name, from the package's own catalog."""
    names = {pascal: name for name, pascal in CATALOG_ENTRY.findall(catalog)}
    if not names:
        raise IconError(f"{CATALOG} names no icon")
    return names


def path_of(svg: str, where: str) -> str:
    """The path data of a Phosphor icon, which draws each icon in filled paths, as Avalonia path markup.

    Nearly every icon is one path. A few Fill icons are two or three parts side by side (the two drives
    of hard-drives-fill); their paths are joined into one shape, which fills the same where they do not
    overlap. SVG fills by the nonzero rule and Avalonia by even-odd unless the markup starts with F1.
    """
    if re.search(r"<(?!svg\b|path\b|/)", svg) or "transform" in svg or "fill-rule" in svg:
        raise IconError(f"{where} is not plain filled paths")
    paths = re.findall(r'<path\b[^>]*\sd="([^"]+)"', svg)
    if not paths:
        raise IconError(f"{where} holds no path")
    if 'viewBox="0 0 256 256"' not in svg:
        raise IconError(f"{where} is not on Phosphor's 256 grid")
    return "F1 " + " ".join(paths)


def csharp(listed: IconList, files: dict[str, str]) -> str:
    """The text of IconData.g.cs: the IconKind and IconWeight lists, and each icon's shape in each weight."""
    catalog = files.get(CATALOG)
    if catalog is None:
        raise IconError(f"the package has no {CATALOG}")
    known = file_names(catalog)
    weights = [weight.capitalize() for weight in listed.weights]
    lines = [
        "// Written by .github/scripts/write_icons.py from Icons.txt; edit the list and run the script, not this file.",
        f"// Phosphor Icons (https://phosphoricons.com, MIT license), @phosphor-icons/core {VERSION}: each icon is",
        "// the filled shape of its weight on Phosphor's 256 grid, as Phosphor writes it.",
        "",
        "namespace Borea.UI;",
        "",
        "/// <summary>The icons of Borea.UI, by Phosphor's names.</summary>",
        "public enum IconKind",
        "{",
        *(f"    {name}," for name in listed.names),
        "}",
        "",
        f"/// <summary>The weights Borea draws its icons in; {weights[0]} is the default.</summary>",
        "public enum IconWeight",
        "{",
        *(f"    {weight}," for weight in weights),
        "}",
        "",
        "internal static class IconData",
        "{",
        "    /// <summary>The path data of an icon in a weight, on Phosphor's 256 grid.</summary>",
        "    internal static string PathOf(IconKind kind, IconWeight weight) => (kind, weight) switch",
        "    {",
    ]
    for name in listed.names:
        file_name = known.get(name)
        if file_name is None:
            raise IconError(f"Phosphor {VERSION} has no icon named {name}")
        for weight in listed.weights:
            where = member(file_name, weight)
            svg = files.get(where)
            if svg is None:
                raise IconError(f"Phosphor {VERSION} has no {weight} {name}")
            data = path_of(svg, where)
            lines.append(f'        (IconKind.{name}, IconWeight.{weight.capitalize()}) => "{data}",')
    lines += [
        "        _ => throw new ArgumentOutOfRangeException(nameof(kind), $\"{kind} {weight}\"),",
        "    };",
        "}",
    ]
    return "\n".join(lines) + "\n"


def download() -> bytes:
    """The package's bytes from npm."""
    with urllib.request.urlopen(TARBALL, timeout=60) as response:
        return response.read()


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--package", type=Path, help=f"a downloaded copy of {TARBALL}, instead of downloading it")
    options = parser.parse_args(arguments)
    try:
        listed = read_list(LIST.read_text(encoding="utf-8"))
        data = options.package.read_bytes() if options.package else download()
        check_integrity(data)
        OUTPUT.write_bytes(csharp(listed, package_files(data)).encode("utf-8"))
    except (IconError, OSError) as error:
        print(f"write_icons: {error}", file=sys.stderr)
        return 1
    print(f"Wrote {len(listed.names)} icons in {len(listed.weights)} weights to {OUTPUT.relative_to(REPOSITORY)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
