#!/usr/bin/env python3
"""Compile the UnityMT Editor assembly without launching the Unity editor.

The sources under Editor/ are compiled with the Roslyn compiler and the managed
reference assemblies that ship inside a Unity installation, so syntax and API
errors in the Unity-facing code surface in seconds instead of after a batch
launch. This is a static type check. It establishes nothing about importing a
stage, editor interaction or rendering, and it is not the editor's own compile:
the editor still uses its generated project files and its own defines.

Usage:
    python Validation~/EditorCompileCheck/run_compile_check.py --editor <path>

<path> is any of the Unity version directory, its Editor directory, the Data
directory inside it, or Unity.exe. There is no default and no fallback.
"""

import argparse
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
SOURCE_ROOT = REPO_ROOT / "Editor"
ASSEMBLY_NAME = "UnityMT.Editor"
# The reference profile the package targets. Unity 6 compiles editor scripts
# against its netstandard 2.1 reference assembly; the editor's own shims are not
# part of that profile and adding them makes duplicate type definitions.
NETSTANDARD_REF = Path("NetStandard") / "ref" / "2.1.0" / "netstandard.dll"
VERSION_DIR = re.compile(r"^(\d{4})\.(\d+)\.(\d+)([a-z]\d+)?$")


def fail(message):
    sys.stdout.flush()
    raise SystemExit("compile check: " + message)


def resolve_data_root(editor_argument):
    """Return the Editor/Data directory for any path inside a Unity install."""
    path = Path(editor_argument).expanduser()
    if not path.exists():
        fail("no such path: {0}".format(editor_argument))
    path = path.resolve()
    if path.is_file():  # Unity.exe
        path = path.parent
    for candidate in (path / "Data", path / "Editor" / "Data", path):
        if (candidate / "Managed" / "UnityEditor.dll").is_file():
            return candidate
    fail(
        "{0} does not contain Editor/Data/Managed/UnityEditor.dll; pass a Unity "
        "version directory such as .../Hub/Editor/6000.0.67f1".format(editor_argument)
    )


def unity_version_of(data_root):
    """Return (version text, major, minor) from the install path, or a fallback."""
    for part in reversed(data_root.parts):
        match = VERSION_DIR.match(part)
        if match:
            return part, int(match.group(1)), int(match.group(2))
    return None, 6000, 0


def platform_defines():
    if sys.platform == "win32":
        return ["UNITY_EDITOR_WIN", "UNITY_STANDALONE_WIN"]
    if sys.platform == "darwin":
        return ["UNITY_EDITOR_OSX", "UNITY_STANDALONE_OSX"]
    return ["UNITY_EDITOR_LINUX", "UNITY_STANDALONE_LINUX"]


def defines_for(major, minor):
    defines = ["UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_64", "UNITY_STANDALONE"]
    defines.extend(platform_defines())
    defines.extend(
        [
            "UNITY_{0}_{1}_OR_NEWER".format(major, minor),
            "UNITY_{0}_{1}".format(major, minor),
            "UNITY_{0}".format(major),
            "UNITY_5_3_OR_NEWER",
        ]
    )
    return defines


def quote(argument):
    """Quote one compiler argument so a path with spaces survives the response file."""
    if any(character.isspace() for character in argument):
        return '"' + argument + '"'
    return argument


def collect_sources():
    sources = sorted(str(path) for path in SOURCE_ROOT.rglob("*.cs"))
    if not sources:
        fail("no C# sources found under {0}".format(SOURCE_ROOT))
    return sources


def build_reference_list(data_root):
    referenced = [
        data_root / "Managed" / "UnityEngine.dll",
        data_root / "Managed" / "UnityEditor.dll",
        data_root / NETSTANDARD_REF,
    ]
    missing = [str(path) for path in referenced if not path.is_file()]
    if missing:
        fail("Unity installation is incomplete, missing:\n  " + "\n  ".join(missing))
    return referenced


def run(data_root, output_dir, keep):
    dotnet = data_root / "NetCoreRuntime" / ("dotnet.exe" if os.name == "nt" else "dotnet")
    compiler = data_root / "DotNetSdkRoslyn" / "csc.dll"
    for path, what in ((dotnet, "the bundled .NET runtime"), (compiler, "the bundled Roslyn compiler")):
        if not path.is_file():
            fail("Unity installation has no {0}: {1}".format(what, path))

    version_text, major, minor = unity_version_of(data_root)
    defines = defines_for(major, minor)
    references = build_reference_list(data_root)
    sources = collect_sources()
    output_dir.mkdir(parents=True, exist_ok=True)
    assembly = output_dir / (ASSEMBLY_NAME + ".dll")
    response = output_dir / "compile.rsp"

    arguments = [
        "-nostdlib+",
        "-nologo",
        "-target:library",
        "-langversion:9.0",
        "-define:" + ";".join(defines),
        # Unity's assemblies are compiled against a different reference
        # revision than this profile, so binding-version warnings are expected.
        "-nowarn:1701,1702",
        "-out:" + quote(str(assembly)),
    ]
    arguments.extend("-r:" + quote(str(path)) for path in references)
    arguments.extend(quote(source) for source in sources)
    response.write_text("\n".join(arguments) + "\n", encoding="utf-8")

    label = version_text or "an install without a version segment in its path"
    version_define = "UNITY_{0}_{1}_OR_NEWER".format(major, minor)
    print("compile check: Unity {0}, {1}".format(label, version_define))
    print("compile check: {0} sources, {1} references".format(len(sources), len(references)))
    completed = subprocess.run(
        # -noconfig must be a command-line argument; csc ignores it in a response file.
        [str(dotnet), str(compiler), "-noconfig", "@" + str(response)],
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    output = completed.stdout.strip()
    if completed.returncode != 0:
        if output:
            print(output)
        fail("{0} source(s) failed to compile against Unity {1}".format(ASSEMBLY_NAME, label))
    if output:
        print(output)
    if not assembly.is_file():
        fail("compiler reported success but wrote no assembly to {0}".format(assembly))
    print(
        "compile check: {0} passed ({1:.1f} KB, {2})".format(
            ASSEMBLY_NAME, assembly.stat().st_size / 1024.0, assembly
        )
    )
    return assembly


def main():
    parser = argparse.ArgumentParser(
        description="Compile the UnityMT Editor assembly against a Unity installation."
    )
    parser.add_argument(
        "--editor",
        required=True,
        metavar="PATH",
        help="Unity version directory, its Editor directory, Editor/Data, or Unity.exe.",
    )
    parser.add_argument(
        "--out",
        metavar="DIR",
        help="Directory for the response file and assembly. Defaults to a temporary "
        "directory that is removed afterwards.",
    )
    parser.add_argument(
        "--keep",
        action="store_true",
        help="Keep a temporary output directory and print its path.",
    )
    options = parser.parse_args()

    data_root = resolve_data_root(options.editor)
    if options.out:
        run(data_root, Path(options.out).expanduser().resolve(), keep=True)
        return 0
    output_dir = Path(tempfile.mkdtemp(prefix="unitymt-editor-compile-"))
    try:
        run(data_root, output_dir, keep=options.keep)
    finally:
        if not options.keep:
            shutil.rmtree(output_dir, ignore_errors=True)
        else:
            print("compile check: output kept at {0}".format(output_dir))
    return 0


if __name__ == "__main__":
    sys.exit(main())
