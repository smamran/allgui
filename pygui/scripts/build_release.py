"""Build the standalone Windows release bundle, native GUI .exe, and .pyzw zipapp."""

from __future__ import annotations

import os
import py_compile
import shutil
import subprocess
import sys
import tempfile
import zipapp
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIST_DIR = os.path.join(ROOT, "dist")
BUILD_DIR = os.path.join(ROOT, "build")
SRC_DIR = os.path.join(ROOT, "src")
NATIVE_DIR = os.path.join(ROOT, "native")
ASSETS_DIR = os.path.join(ROOT, "assets")

SKIP_STDLIB_DIRS = {
    "__pycache__",
    "ensurepip",
    "idlelib",
    "lib2to3",
    "pydoc_data",
    "site-packages",
    "test",
    "tkinter",
    "turtledemo",
    "unittest",
    "venv",
}


def find_vcvars64() -> str | None:
    """Locate vcvars64.bat via vswhere.exe or standard Visual Studio install paths."""
    vswhere = os.path.join(
        os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)"),
        "Microsoft Visual Studio",
        "Installer",
        "vswhere.exe",
    )
    if os.path.isfile(vswhere):
        res = subprocess.run(
            [vswhere, "-latest", "-products", "*", "-property", "installationPath"],
            capture_output=True,
            text=True,
            check=False,
        )
        install_path = res.stdout.strip()
        if install_path:
            candidate = os.path.join(install_path, "VC", "Auxiliary", "Build", "vcvars64.bat")
            if os.path.isfile(candidate):
                return candidate

    cl_path = shutil.which("cl.exe")
    if cl_path:
        # e.g. ...\VC\Tools\MSVC\<ver>\bin\Hostx64\x64\cl.exe -> ...\VC\Auxiliary\Build\vcvars64.bat
        parts = os.path.normpath(cl_path).split(os.sep)
        if "VC" in parts:
            vc_idx = parts.index("VC")
            candidate = os.path.join(os.sep.join(parts[: vc_idx + 1]), "Auxiliary", "Build", "vcvars64.bat")
            if os.path.isfile(candidate):
                return candidate
    return None


def get_msvc_env() -> dict[str, str]:
    """Return an environment dictionary with x64 MSVC/Windows SDK INCLUDE/LIB/PATH configured."""
    env = os.environ.copy()
    if env.get("INCLUDE") and env.get("LIB") and shutil.which("rc.exe") and shutil.which("cl.exe"):
        return env

    vcvars = find_vcvars64()
    if not vcvars:
        return env

    out = subprocess.check_output(
        f'cmd /s /c ""{vcvars}" >nul 2>&1 && set"',
        shell=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )
    for line in out.splitlines():
        if "=" in line:
            k, v = line.split("=", 1)
            env[k] = v
    return env


def find_vs_tool(name: str, env: dict[str, str]) -> str:
    found = shutil.which(name, path=env.get("PATH"))
    if found:
        return found
    raise FileNotFoundError(
        f"Required build tool {name!r} not found in PATH. Run from a Visual Studio Developer Prompt or ensure MSVC/Windows SDK tools are in PATH."
    )


def build_icon() -> None:
    subprocess.run([sys.executable, os.path.join(ROOT, "scripts", "generate_icon.py")], check=True)


def build_python_zip(zip_path: str) -> None:
    """Package compiled stdlib (.pyc) + pygui package into python3xx.zip."""
    stdlib_dir = os.path.dirname(os.__file__)
    pkg_dir = os.path.join(SRC_DIR, "pygui")

    with tempfile.TemporaryDirectory() as stage_dir:
        with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
            # 1. Compile and add stdlib modules
            for dirpath, dirnames, filenames in os.walk(stdlib_dir):
                rel_dir = os.path.relpath(dirpath, stdlib_dir)
                if rel_dir == ".":
                    dirnames[:] = [d for d in dirnames if d not in SKIP_STDLIB_DIRS]
                else:
                    top_part = rel_dir.split(os.sep)[0]
                    if top_part in SKIP_STDLIB_DIRS:
                        dirnames[:] = []
                        continue
                    dirnames[:] = [d for d in dirnames if d != "__pycache__"]

                for fname in filenames:
                    if not fname.endswith(".py"):
                        continue
                    src_file = os.path.join(dirpath, fname)
                    rel_py = fname if rel_dir == "." else os.path.join(rel_dir, fname)
                    rel_pyc = rel_py + "c"  # .py -> .pyc
                    out_pyc = os.path.join(stage_dir, rel_pyc)
                    os.makedirs(os.path.dirname(out_pyc), exist_ok=True)
                    py_compile.compile(src_file, cfile=out_pyc, dfile=rel_py, optimize=1, doraise=True)
                    zf.write(out_pyc, arcname=rel_pyc.replace(os.sep, "/"))

            # 2. Compile and add pygui package (plus bundled PNG assets)
            for dirpath, dirnames, filenames in os.walk(pkg_dir):
                dirnames[:] = [d for d in dirnames if d != "__pycache__"]
                rel_dir = os.path.relpath(dirpath, SRC_DIR)
                for fname in filenames:
                    src_file = os.path.join(dirpath, fname)
                    if fname.endswith(".png"):
                        rel_asset = os.path.join(rel_dir, fname)
                        zf.write(src_file, arcname=rel_asset.replace(os.sep, "/"))
                        continue
                    if not fname.endswith(".py"):
                        continue
                    rel_py = os.path.join(rel_dir, fname)
                    rel_pyc = rel_py + "c"
                    out_pyc = os.path.join(stage_dir, rel_pyc)
                    os.makedirs(os.path.dirname(out_pyc), exist_ok=True)
                    py_compile.compile(src_file, cfile=out_pyc, dfile=rel_py, optimize=1, doraise=True)
                    zf.write(out_pyc, arcname=rel_pyc.replace(os.sep, "/"))


def build_native_exe(app_dir: str, py_ver_tag: str) -> str:
    """Compile resource script and C launcher into pygui.exe."""
    env = get_msvc_env()
    rc_exe = find_vs_tool("rc.exe", env)
    cl_exe = find_vs_tool("cl.exe", env)

    os.makedirs(BUILD_DIR, exist_ok=True)
    res_path = os.path.join(BUILD_DIR, "app.res")
    rc_path = os.path.join(NATIVE_DIR, "app.rc")
    c_path = os.path.join(NATIVE_DIR, "launcher.c")
    exe_path = os.path.join(app_dir, "pygui.exe")

    subprocess.run([rc_exe, "/nologo", "/fo", res_path, rc_path], env=env, check=True)

    py_include = os.path.join(sys.base_prefix, "include")
    py_lib = os.path.join(sys.base_prefix, "libs", f"python{py_ver_tag}.lib")
    if not os.path.isfile(py_lib):
        raise FileNotFoundError(f"Expected Python import library at {py_lib}")

    zip_macro = f'/DPY_ZIP_NAME=L"python{py_ver_tag}.zip"'
    cmd = [
        cl_exe,
        "/nologo",
        "/O2",
        "/W3",
        "/MD",
        "/DUNICODE",
        "/D_UNICODE",
        zip_macro,
        f"/I{py_include}",
        f"/Fo{BUILD_DIR}\\",
        f"/Fe{exe_path}",
        c_path,
        res_path,
        "/link",
        py_lib,
        "user32.lib",
        "/SUBSYSTEM:WINDOWS",
        "/ENTRY:wWinMainCRTStartup",
    ]
    subprocess.run(cmd, env=env, check=True)
    return exe_path


def copy_runtime_binaries(app_dir: str, py_ver_tag: str) -> None:
    """Copy minimal Python DLLs and _ctypes extension into the release directory."""
    dll_names = [
        f"python{py_ver_tag}.dll",
        "python3.dll",
        "vcruntime140.dll",
        "vcruntime140_1.dll",
    ]
    for name in dll_names:
        src = os.path.join(sys.base_prefix, name)
        if os.path.isfile(src):
            shutil.copy2(src, os.path.join(app_dir, name))

    dlls_src = os.path.join(sys.base_prefix, "DLLs")
    dlls_dst = os.path.join(app_dir, "DLLs")
    os.makedirs(dlls_dst, exist_ok=True)
    for ext_name in ("_ctypes.pyd", "libffi-8.dll", "_uuid.pyd"):
        src = os.path.join(dlls_src, ext_name)
        if os.path.isfile(src):
            shutil.copy2(src, os.path.join(dlls_dst, ext_name))

    shutil.copy2(os.path.join(ASSETS_DIR, "app_icon.ico"), os.path.join(app_dir, "app_icon.ico"))


def build_pyzw() -> str:
    """Build a standalone .pyzw GUI zipapp runnable with pythonw.exe."""
    pyzw_path = os.path.join(DIST_DIR, "pygui.pyzw")
    with tempfile.TemporaryDirectory() as stage_dir:
        shutil.copytree(
            os.path.join(SRC_DIR, "pygui"),
            os.path.join(stage_dir, "pygui"),
            ignore=shutil.ignore_patterns("__pycache__", "*.pyc"),
        )
        zipapp.create_archive(
            stage_dir,
            target=pyzw_path,
            main="pygui.__main__:main",
            compressed=True,
        )
    return pyzw_path


def main() -> int:
    py_ver_tag = f"{sys.version_info.major}{sys.version_info.minor}"
    app_dir = os.path.join(DIST_DIR, "pygui")

    if os.path.isdir(app_dir):
        shutil.rmtree(app_dir)
    os.makedirs(app_dir, exist_ok=True)

    print("[1/5] Generating cute app icon...")
    build_icon()

    print("[2/5] Compiling native Windows GUI launcher with embedded icon & manifest...")
    exe_path = build_native_exe(app_dir, py_ver_tag)

    print("[3/5] Copying minimal Python runtime DLLs...")
    copy_runtime_binaries(app_dir, py_ver_tag)

    print(f"[4/5] Packaging compiled stdlib + pygui into python{py_ver_tag}.zip...")
    zip_path = os.path.join(app_dir, f"python{py_ver_tag}.zip")
    build_python_zip(zip_path)

    print("[5/5] Creating portable zipapp (.pyzw) and release archive (.zip)...")
    pyzw_path = build_pyzw()
    archive_base = os.path.join(DIST_DIR, "pygui-win64")
    archive_path = shutil.make_archive(archive_base, "zip", root_dir=DIST_DIR, base_dir="pygui")

    print("\nRelease build complete:")
    print(f"  Executable : {exe_path}")
    print(f"  Zipapp     : {pyzw_path}")
    print(f"  Archive    : {archive_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
