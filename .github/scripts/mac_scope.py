"""Keep a macOS changeset out of Windows and Studio-owned paths."""
import os
import subprocess
import sys

MAC = ("prototypes/macos/", "desktop/Mac/", "desktop/MacTests/")
SUPPORT = ("docs/", ".github/scripts/")
FILES = {"AGENTS.md", ".github/workflows/macos.yml"}


def inside(path, directory):
    return path == directory or path.startswith(directory + "/")


def blocked(paths, branch, manifest):
    if not (branch.endswith("macos-avalonia") or branch.startswith("macos/") or
            any(p.startswith(MAC) for p in paths)):
        return []
    shared = [s for s in manifest if s and not s.startswith("!")]
    excluded = [s[1:] for s in manifest if s.startswith("!")]
    def owned(path):
        return (any(inside(path, p) for p in shared) and
                not any(inside(path, p) for p in excluded))
    return [p for p in paths if owned(p) or
            (p not in FILES and not p.startswith(MAC + SUPPORT))]


def git(*args):
    return subprocess.check_output(["git", *args])


if __name__ == "__main__":
    base, branch = sys.argv[1:]
    # The base supplies the boundaries. Report both sides of a rename.
    manifest = git("show", base + ":tools/shared/paths.txt").decode("utf-8-sig").splitlines()
    paths = [os.fsdecode(p) for p in git("diff", "--no-renames", "--name-only", "-z",
                                         base, "HEAD", "--").split(b"\0") if p]
    failures = blocked(paths, branch, manifest)
    for path in failures:
        print(f"Outside macOS scope: {path!r}. Split the change; see AGENTS.md.")
    if failures:
        sys.exit(1)
    print(f"Checked {len(paths)} paths against {base}.")
