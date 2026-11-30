use std::env;
use std::path::{Path, PathBuf};
use std::process::Command;

fn main() {
    println!("cargo:rerun-if-changed=assets/allgui-launcher.rc");
    println!("cargo:rerun-if-changed=assets/allgui-launcher.ico");
    println!("cargo:rerun-if-changed=assets/logo");

    let out_dir = PathBuf::from(env::var("OUT_DIR").expect("OUT_DIR not set"));
    generate_embedded_logos(&out_dir);

    if env::var("CARGO_CFG_TARGET_OS").as_deref() != Ok("windows") {
        return;
    }

    let res_path = out_dir.join("allgui-launcher.res");
    let rc_input = Path::new("assets/allgui-launcher.rc");

    let Some(rc_exe) = find_rc_exe() else {
        println!("cargo:warning=Windows SDK rc.exe not found; skipping .exe icon embedding");
        return;
    };

    let status = Command::new(rc_exe)
        .args(["/nologo", "/fo"])
        .arg(&res_path)
        .arg(rc_input)
        .status();

    match status {
        Ok(s) if s.success() => {
            println!("cargo:rustc-link-arg-bins={}", res_path.display());
        }
        Ok(s) => {
            println!("cargo:warning=rc.exe exited with {s}; skipping .exe icon embedding");
        }
        Err(err) => {
            println!("cargo:warning=failed to run rc.exe ({err}); skipping .exe icon embedding");
        }
    }
}

fn find_rc_exe() -> Option<PathBuf> {
    if Command::new("rc.exe").arg("/?").output().is_ok() {
        return Some(PathBuf::from("rc.exe"));
    }

    let sdk_bin = Path::new(r"C:\Program Files (x86)\Windows Kits\10\bin");
    let entries = std::fs::read_dir(sdk_bin).ok()?;
    let mut candidates: Vec<PathBuf> = entries
        .filter_map(|e| e.ok().map(|entry| entry.path()))
        .collect();
    candidates.sort();
    candidates.reverse();

    for ver_dir in candidates {
        for arch in ["x64", "x86"] {
            let candidate = ver_dir.join(arch).join("rc.exe");
            if candidate.is_file() {
                return Some(candidate);
            }
        }
    }
    None
}

fn generate_embedded_logos(out_dir: &Path) {
    let logo_dir = Path::new("assets/logo");
    let rgba_out = out_dir.join("logos_rgba");
    let _ = std::fs::create_dir_all(&rgba_out);

    let mut entries: Vec<(String, PathBuf)> = Vec::new();
    if let Ok(read_dir) = std::fs::read_dir(logo_dir) {
        for entry in read_dir.flatten() {
            let path = entry.path();
            if path.extension().and_then(|e| e.to_str()) == Some("png") {
                println!("cargo:rerun-if-changed={}", path.display());
                if let Some(stem) = path.file_stem().and_then(|s| s.to_str()) {
                    entries.push((stem.to_string(), path));
                }
            }
        }
    }
    entries.sort_by(|a, b| a.0.cmp(&b.0));

    let ps_script = r#"
Add-Type -AssemblyName System.Drawing
$srcDir = $args[0]
$dstDir = $args[1]
Get-ChildItem -Path $srcDir -Filter '*.png' | ForEach-Object {
    $bmp = [System.Drawing.Bitmap]::new($_.FullName)
    $w = $bmp.Width
    $h = $bmp.Height
    $rect = [System.Drawing.Rectangle]::new(0, 0, $w, $h)
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $byteCount = $w * $h * 4
        $bgra = New-Object byte[] $byteCount
        for ($y = 0; $y -lt $h; $y++) {
            $srcPtr = [IntPtr]::Add($data.Scan0, $y * $data.Stride)
            [System.Runtime.InteropServices.Marshal]::Copy($srcPtr, $bgra, $y * $w * 4, $w * 4)
        }
        $rgba = New-Object byte[] ($byteCount + 8)
        [BitConverter]::GetBytes([uint32]$w).CopyTo($rgba, 0)
        [BitConverter]::GetBytes([uint32]$h).CopyTo($rgba, 4)
        for ($i = 0; $i -lt $byteCount; $i += 4) {
            $rgba[$i + 8]     = $bgra[$i + 2]
            $rgba[$i + 8 + 1] = $bgra[$i + 1]
            $rgba[$i + 8 + 2] = $bgra[$i]
            $rgba[$i + 8 + 3] = $bgra[$i + 3]
        }
        $outFile = Join-Path $dstDir ($_.BaseName + '.rgba')
        [System.IO.File]::WriteAllBytes($outFile, $rgba)
    } finally {
        $bmp.UnlockBits($data)
        $bmp.Dispose()
    }
}
"#;

    let mut generated_ok = false;
    if !entries.is_empty() {
        let script_path = out_dir.join("convert_logos.ps1");
        if std::fs::write(&script_path, ps_script).is_ok() {
            if let Ok(status) = Command::new("powershell")
                .args(["-NoProfile", "-ExecutionPolicy", "Bypass", "-File"])
                .arg(&script_path)
                .arg(logo_dir)
                .arg(&rgba_out)
                .status()
            {
                generated_ok = status.success();
            }
        }
    }

    let mut rs = String::from("pub fn embedded_logo_rgba(id: &str) -> Option<(u32, u32, &'static [u8])> {\n    match id {\n");
    if generated_ok {
        for (id, _) in &entries {
            let rgba_file = rgba_out.join(format!("{id}.rgba"));
            if rgba_file.is_file() {
                rs.push_str(&format!(
                    "        {id:?} => {{\n            const RAW: &[u8] = include_bytes!(r\"{}\");\n            if RAW.len() >= 8 {{\n                let w = u32::from_le_bytes([RAW[0], RAW[1], RAW[2], RAW[3]]);\n                let h = u32::from_le_bytes([RAW[4], RAW[5], RAW[6], RAW[7]]);\n                Some((w, h, &RAW[8..]))\n            }} else {{\n                None\n            }}\n        }}\n",
                    rgba_file.display()
                ));
            }
        }
    }
    rs.push_str("        _ => None,\n    }\n}\n");
    let _ = std::fs::write(out_dir.join("embedded_logos.rs"), rs);
}
