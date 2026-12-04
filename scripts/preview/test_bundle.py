"""Regression checks for the archive allowlist. No SDK or browser required."""
from io import BytesIO
import stat
import unittest
from zipfile import ZipFile, ZipInfo

from bundle import ROOT, UI, apphost, host_files, inspect, launcher, required


class BundleChecks(unittest.TestCase):
    rid = "osx-arm64"

    def check(self, extra=None, omit=None):
        files = {
            **dict.fromkeys(host_files(self.rid), b"synthetic binary"),
            **required(self.rid),
            UI + "notices/3rdpartylicenses.txt": b"test notice",
            UI + "index.html": b"<mr-root></mr-root>",
            UI + "main-ABCDEFGH.js": b"// synthetic",
            UI + "styles-ABCDEFGH.css": b"/* synthetic */",
            UI + "media/newsreader-latin-400-normal-ABCDEFGH.woff2": b"synthetic font",
            **(extra or {}),
        }
        if omit:
            del files[omit]
        with BytesIO() as raw:
            with ZipFile(raw, "w") as archive:
                for name, contents in files.items():
                    info = ZipInfo(name)
                    mode = 0o755 if name in {apphost(self.rid), launcher(self.rid)} else 0o644
                    info.external_attr = (stat.S_IFREG | mode) << 16
                    archive.writestr(info, contents)
            with ZipFile(raw) as archive:
                inspect(archive, self.rid)

    def test_expected_layout(self):
        self.check()

    def test_refuses_unexpected_members(self):
        for member in (".git/config", "node_modules/package/index.js", "docs/specs/fixture.json",
                       UI + "map.png", UI + "media/scan.pdf", "operator.key", "../escape"):
            with self.subTest(member=member), self.assertRaisesRegex(ValueError, "Unexpected archive member"):
                self.check({member: b"synthetic"})

    def test_requires_verbatim_notices(self):
        for name in ("NOTICE", "LICENSE", "DISCLAIMER.txt"):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "Missing required member"):
                self.check(omit=name)
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "Required content differs"):
                self.check({name: b"altered"})

    def test_refuses_linked_fixture_inside_host(self):
        fixture = ROOT / "docs/specs/fixtures/combat-content-v7.canonical.json"
        with self.assertRaisesRegex(ValueError, "excluded docs/specs fixture"):
            self.check({apphost(self.rid): b"synthetic prefix" + fixture.read_bytes()})
