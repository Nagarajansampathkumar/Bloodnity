import unittest

from tools.release_docs import END, START, render, update


class ReleaseDocs(unittest.TestCase):
    def test_version_change_updates_all_downloads_and_git_pin(self):
        old = render("0.3.0", "com.bloodnity.live")
        base = f"Intro\n{START}\n{old}\n{END}\nEnd"
        block = render("1.12.3", "com.bloodnity.live")
        result = update(base, block)
        self.assertEqual(update(result, block), result)
        self.assertTrue(result.startswith("Intro\n") and result.endswith("\nEnd"))
        self.assertNotIn("0.3.0", result)
        for asset in ("Bloodnity-1.12.3.unitypackage", "com.bloodnity.live-1.12.3.tgz"):
            for suffix in ("", ".sha256"):
                self.assertIn(f"/releases/download/v1.12.3/{asset}{suffix})", result)
        self.assertIn("/releases/tag/v1.12.3", result)
        self.assertIn("?path=/unity/com.bloodnity.live#v1.12.3", result)

    def test_malformed_markers_are_rejected(self):
        for text in ("", END + START, START + END + END):
            with self.assertRaises(ValueError):
                update(text, "replacement")

    def test_non_release_versions_are_rejected(self):
        for version in ("v1.2.3", "1.2", "1.2.3-rc", "01.2.3", "../main"):
            with self.assertRaises(ValueError):
                render(version, "com.bloodnity.live")
