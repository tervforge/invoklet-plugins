import io
import json
import unittest
import urllib.error
import zipfile
from unittest.mock import patch

from static_feed import mirror


class MirrorTests(unittest.TestCase):
    def setUp(self):
        self.primary = "https://packages.example/"
        self.public = "https://pages.example/"
        self.package_id = "tervforge.invoklet.connector.test"
        self.package_path = f"{self.package_id}/1.0.0/{self.package_id}.1.0.0.nupkg"
        package = io.BytesIO()
        with zipfile.ZipFile(package, "w") as archive:
            archive.writestr("test.nuspec", f"<package><metadata><id>{self.package_id}</id>"
                             "<version>1.0.0</version></metadata></package>")
        self.old_package = package.getvalue()

    def respond(self, request, timeout):
        url = request.full_url
        if url.startswith(self.public):
            self.assertIsNone(request.get_header("Authorization"))
        if url in (self.primary + "index.json", self.public + "index.json"):
            base = url.removesuffix("index.json")
            return io.BytesIO(json.dumps({"resources": [
                {"@id": base + "flat/", "@type": "PackageBaseAddress/3.0.0"},
            ]}).encode())
        if url == self.primary + f"flat/{self.package_id}/index.json":
            return io.BytesIO(b'{"versions":["1.0.0","1.1.0"]}')
        if url == self.public + "flat/" + self.package_path:
            return io.BytesIO(self.old_package)
        if url == self.primary + "flat/" + self.package_path:
            raise urllib.error.HTTPError(url, 403, "Forbidden", {}, None)
        raise AssertionError(f"Unexpected URL: {url}")

    @patch("urllib.request.urlopen")
    def test_mirror_uses_the_previous_public_package_when_historical_download_is_forbidden(self, open_url):
        open_url.side_effect = self.respond

        packages = mirror(self.primary + "index.json", {self.package_id: {"1.1.0"}},
                          "test-token", self.public + "index.json")

        self.assertEqual([self.old_package], packages)

    @patch("urllib.request.urlopen")
    def test_mirror_reports_forbidden_download_when_there_is_no_previous_feed(self, open_url):
        open_url.side_effect = self.respond

        with self.assertRaisesRegex(SystemExit, "answered 403"):
            mirror(self.primary + "index.json", {self.package_id: {"1.1.0"}}, "test-token")
