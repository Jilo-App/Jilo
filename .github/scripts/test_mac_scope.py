import unittest
from mac_scope import blocked


class Scope(unittest.TestCase):
    def test_platform_and_shared_boundaries(self):
        mac = "prototypes/macos/App.cs"
        manifest = ["desktop/Core", "future/shared", "!future/shared/docs"]
        allowed = [mac, "desktop/MacTests/Test.cs", "AGENTS.md", "docs/macos.ru.md",
                   ".github/workflows/macos.yml"]
        self.assertEqual(blocked(allowed, "macos-avalonia", manifest), [])
        for path in ("desktop/Core/Model.cs", "desktop/Canvas/Tool.cs", "desktop/Windows/File.cs",
                     "desktop/Installer/build.ps1", "tools/shared/paths.txt", "build.ps1",
                     "desktop/MacOther/File.cs", ".github/workflows/take-studio.yml",
                     ".github/workflows/build.yml"):
            self.assertEqual(blocked([mac, path], "feature", manifest), [path])
            self.assertEqual(blocked([path], "macos-avalonia", manifest), [path])
        self.assertEqual(blocked(["build.ps1"], "windows", manifest), [])
        self.assertEqual(blocked([mac, "desktop/Mac/new.cs"], "feature",
                                 ["desktop/Mac", "!desktop/Mac/new.cs"]), [])
        self.assertEqual(blocked([mac], "feature", ["prototypes/macos"]), [mac])


if __name__ == "__main__":
    unittest.main()
