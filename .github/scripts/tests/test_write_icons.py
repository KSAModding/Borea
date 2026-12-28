"""Tests for write_icons.py."""

from __future__ import annotations

import base64
import hashlib
import io
import re
import sys
import tarfile
import unittest
from pathlib import Path

SCRIPTS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPTS))

import write_icons as icons  # noqa: E402

SVG = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256" fill="currentColor"><path d="{}"/></svg>'


def package(files: dict[str, str]) -> bytes:
    """A gzipped tar laid out as npm packs @phosphor-icons/core."""
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w:gz") as archive:
        for name, text in files.items():
            data = text.encode("utf-8")
            member = tarfile.TarInfo(f"package/assets/{name}")
            member.size = len(data)
            archive.addfile(member, io.BytesIO(data))
    return buffer.getvalue()


def integrity(data: bytes) -> str:
    return "sha512-" + base64.b64encode(hashlib.sha512(data).digest()).decode("ascii")


class ReadListTests(unittest.TestCase):
    def test_reads_weights_and_names_in_order_and_skips_comments(self):
        listed = icons.read_list("# the list\n\nWeights: Regular Bold  # the first is the default\n\nHouse\nDotsThreeVertical  # three dots\n")
        self.assertEqual(icons.IconList(("regular", "bold"), ("House", "DotsThreeVertical")), listed)

    def test_rejects_a_line_that_is_not_one_name(self):
        with self.assertRaisesRegex(icons.IconError, "line 2"):
            icons.read_list("Weights: Regular\nHouse regular\n")

    def test_rejects_a_name_not_in_pascal_case(self):
        with self.assertRaisesRegex(icons.IconError, "line 2"):
            icons.read_list("Weights: Regular\nmagnifying-glass\n")

    def test_rejects_an_unknown_weight(self):
        with self.assertRaisesRegex(icons.IconError, "Duotone"):
            icons.read_list("Weights: Regular Duotone\nHouse\n")

    def test_rejects_a_weight_not_written_as_in_csharp(self):
        with self.assertRaisesRegex(icons.IconError, "'bold'"):
            icons.read_list("Weights: Regular bold\nHouse\n")

    def test_rejects_a_list_without_weights(self):
        with self.assertRaisesRegex(icons.IconError, "no weights"):
            icons.read_list("House\n")

    def test_rejects_a_name_listed_twice(self):
        with self.assertRaisesRegex(icons.IconError, "House is listed twice"):
            icons.read_list("Weights: Regular\nHouse\nHouse\n")

    def test_the_weight_names_the_file(self):
        self.assertEqual("package/assets/regular/house.svg", icons.member("house", "regular"))
        self.assertEqual("package/assets/fill/star-fill.svg", icons.member("star", "fill"))


class PathOfTests(unittest.TestCase):
    def test_takes_the_one_path(self):
        self.assertEqual("F1 M0,0Z", icons.path_of(SVG.format("M0,0Z"), "x.svg"))

    def test_joins_an_icon_drawn_in_parts(self):
        svg = '<svg viewBox="0 0 256 256"><path d="M0,0Z"/><path d="M8,8Z"/></svg>'
        self.assertEqual("F1 M0,0Z M8,8Z", icons.path_of(svg, "x.svg"))

    def test_rejects_other_shapes(self):
        svg = '<svg viewBox="0 0 256 256"><rect width="8" height="8"/><path d="M0,0Z"/></svg>'
        with self.assertRaisesRegex(icons.IconError, "not plain filled paths"):
            icons.path_of(svg, "x.svg")


CATALOG = """const n = [
  {
    name: "house",
    pascal_name: "House",
    categories: [e.MAP],
  },
  {
    name: "plus",
    pascal_name: "Plus",
  },
];"""


class PackageTests(unittest.TestCase):
    def test_a_package_with_another_hash_is_refused(self):
        data = package({"regular/house.svg": SVG.format("M0,0Z")})
        icons.check_integrity(data, integrity(data))
        with self.assertRaisesRegex(icons.IconError, "pinned hash"):
            icons.check_integrity(data + b"\0", integrity(data))

    def test_reads_file_names_from_the_catalog(self):
        self.assertEqual({"House": "house", "Plus": "plus"}, icons.file_names(CATALOG))

    def test_writes_each_listed_icon_in_each_weight(self):
        files = {
            icons.CATALOG: CATALOG,
            "package/assets/regular/house.svg": SVG.format("M0,0H256Z"),
            "package/assets/bold/house-bold.svg": SVG.format("M0,0H128Z"),
            "package/assets/regular/plus.svg": SVG.format("M128,0V256Z"),
            "package/assets/bold/plus-bold.svg": SVG.format("M128,0V128Z"),
        }
        text = icons.csharp(icons.read_list("Weights: Regular Bold\nHouse\nPlus\n"), files)
        self.assertIn("public enum IconKind\n{\n    House,\n    Plus,\n}", text)
        self.assertIn("public enum IconWeight\n{\n    Regular,\n    Bold,\n}", text)
        self.assertIn('(IconKind.House, IconWeight.Regular) => "F1 M0,0H256Z",', text)
        self.assertIn('(IconKind.House, IconWeight.Bold) => "F1 M0,0H128Z",', text)
        self.assertIn('(IconKind.Plus, IconWeight.Bold) => "F1 M128,0V128Z",', text)

    def test_names_an_icon_the_package_lacks(self):
        files = {icons.CATALOG: CATALOG, "package/assets/regular/house.svg": SVG.format("M0,0Z")}
        with self.assertRaisesRegex(icons.IconError, "no icon named Compass"):
            icons.csharp(icons.read_list("Weights: Regular\nCompass\n"), files)

    def test_names_a_weight_the_package_lacks(self):
        files = {icons.CATALOG: CATALOG, "package/assets/regular/house.svg": SVG.format("M0,0Z")}
        with self.assertRaisesRegex(icons.IconError, "no thin House"):
            icons.csharp(icons.read_list("Weights: Regular Thin\nHouse\n"), files)


class RepositoryTests(unittest.TestCase):
    def test_the_written_file_holds_what_the_list_names(self):
        listed = icons.read_list(icons.LIST.read_text(encoding="utf-8"))
        text = icons.OUTPUT.read_text(encoding="utf-8")
        kinds = re.search(r"public enum IconKind\n\{\n(.*?)\}", text, re.S).group(1).split()
        weights = re.search(r"public enum IconWeight\n\{\n(.*?)\}", text, re.S).group(1).split()
        self.assertEqual([f"{name}," for name in listed.names], kinds)
        self.assertEqual([f"{weight.capitalize()}," for weight in listed.weights], weights)
        pairs = re.findall(r"\(IconKind\.(\w+), IconWeight\.(\w+)\) =>", text)
        self.assertEqual([(name, weight.capitalize()) for name in listed.names for weight in listed.weights], pairs)

    def test_the_written_file_names_the_pinned_version(self):
        self.assertIn(f"@phosphor-icons/core {icons.VERSION}", icons.OUTPUT.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
