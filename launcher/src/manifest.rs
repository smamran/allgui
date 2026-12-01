use serde::{Deserialize, Serialize};
use std::collections::BTreeMap;
use std::fs;
use std::path::{Path, PathBuf};

const EMBEDDED_MANIFEST: &str = include_str!("../apps.json");

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppSpec {
    pub id: String,
    pub name: String,
    pub language: String,
    pub framework: String,
    pub cwd: String,
    pub binary_path: Option<String>,
    pub build_cmd: Option<String>,
    pub run_cmd: String,
    #[serde(default)]
    pub env: BTreeMap<String, String>,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
pub struct Manifest {
    pub apps: Vec<AppSpec>,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum BuildStatus {
    Built,
    Missing,
    Ready,
}

impl BuildStatus {
    pub fn label(self) -> &'static str {
        match self {
            BuildStatus::Built => "Built",
            BuildStatus::Missing => "Missing",
            BuildStatus::Ready => "Ready",
        }
    }
}

/// Checks whether a directory looks like a self-contained portable release bundle
/// (`apps/apps.json` + `apps/<id>` directories).
pub fn is_valid_portable_root(path: &Path) -> bool {
    let apps_dir = path.join("apps");
    let manifest_path = apps_dir.join("apps.json");
    if !path.is_dir() || !apps_dir.is_dir() || !manifest_path.is_file() {
        return false;
    }
    let Ok(text) = fs::read_to_string(&manifest_path) else {
        return false;
    };
    let Ok(manifest) = serde_json::from_str::<Manifest>(&text) else {
        return false;
    };
    manifest.apps.is_empty()
        || manifest
            .apps
            .iter()
            .any(|app| path.join(&app.cwd).is_dir() || apps_dir.join(&app.id).is_dir())
}

/// Checks whether a directory looks like the `allgui` repository root or portable bundle root,
/// deriving expected app directories dynamically from `launcher/apps.json` or the embedded manifest.
pub fn is_valid_repo_root(path: &Path) -> bool {
    if !path.is_dir() {
        return false;
    }
    if is_valid_portable_root(path) {
        return true;
    }
    let repo_manifest = path.join("launcher").join("apps.json");
    let manifest_text = if repo_manifest.is_file() {
        fs::read_to_string(&repo_manifest).ok()
    } else {
        Some(EMBEDDED_MANIFEST.to_string())
    };
    let Some(text) = manifest_text else {
        return false;
    };
    let Ok(manifest) = serde_json::from_str::<Manifest>(&text) else {
        return false;
    };
    if manifest.apps.is_empty() {
        return repo_manifest.is_file();
    }
    let count = manifest
        .apps
        .iter()
        .filter(|app| path.join(&app.cwd).is_dir())
        .count();
    let min_required = if repo_manifest.is_file() {
        1
    } else {
        (manifest.apps.len() / 2).max(1)
    };
    count >= min_required
}

/// Automatically locates the portable bundle root or `allgui` repository root
/// from the executable directory, CWD, or ancestor directories.
pub fn resolve_repo_root() -> Option<PathBuf> {
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            if is_valid_portable_root(dir) {
                return Some(dir.to_path_buf());
            }
        }
    }
    if let Ok(cwd) = std::env::current_dir() {
        if is_valid_portable_root(&cwd) {
            return Some(cwd);
        }
        for ancestor in cwd.ancestors().take(6) {
            if is_valid_repo_root(ancestor) {
                return Some(ancestor.to_path_buf());
            }
        }
    }
    if let Ok(exe) = std::env::current_exe() {
        for ancestor in exe.ancestors().take(7) {
            if is_valid_repo_root(ancestor) {
                return Some(ancestor.to_path_buf());
            }
        }
    }
    None
}

/// Loads `apps.json` from `<root>/apps/apps.json`, `<root>/launcher/apps.json`,
/// `<exe_dir>/apps/apps.json`, or `<cwd>`, falling back to the compile-time embedded manifest.
pub fn load_manifest(repo_root: Option<&Path>) -> Result<(Manifest, String), String> {
    let mut candidates = Vec::new();
    if let Some(root) = repo_root {
        candidates.push(root.join("apps").join("apps.json"));
        candidates.push(root.join("launcher").join("apps.json"));
    }
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            candidates.push(dir.join("apps").join("apps.json"));
            candidates.push(dir.join("apps.json"));
        }
    }
    if let Ok(cwd) = std::env::current_dir() {
        candidates.push(cwd.join("apps").join("apps.json"));
        candidates.push(cwd.join("apps.json"));
        candidates.push(cwd.join("launcher").join("apps.json"));
    }

    for path in candidates {
        if path.is_file() {
            let text = fs::read_to_string(&path)
                .map_err(|e| format!("Failed to read {}: {e}", path.display()))?;
            let parsed: Manifest = serde_json::from_str(&text)
                .map_err(|e| format!("Failed to parse {}: {e}", path.display()))?;
            return Ok((parsed, path.display().to_string()));
        }
    }

    let parsed: Manifest = serde_json::from_str(EMBEDDED_MANIFEST)
        .map_err(|e| format!("Failed to parse embedded apps.json: {e}"))?;
    Ok((parsed, "embedded apps.json".to_string()))
}

pub fn inspect_binary(repo_root: Option<&Path>, app: &AppSpec) -> (BuildStatus, Option<u64>, Option<PathBuf>) {
    let Some(root) = repo_root else {
        return (
            if app.binary_path.is_some() {
                BuildStatus::Missing
            } else {
                BuildStatus::Ready
            },
            None,
            None,
        );
    };

    let app_dir = root.join(&app.cwd);
    match &app.binary_path {
        None => (BuildStatus::Ready, None, None),
        Some(rel_bin) => {
            let full = app_dir.join(rel_bin);
            match fs::metadata(&full) {
                Ok(meta) if meta.is_file() => (BuildStatus::Built, Some(meta.len()), Some(full)),
                _ => (BuildStatus::Missing, None, Some(full)),
            }
        }
    }
}

pub fn format_bytes(bytes: u64) -> String {
    const KB: f64 = 1024.0;
    const MB: f64 = KB * 1024.0;
    const GB: f64 = MB * 1024.0;
    let b = bytes as f64;
    if b >= GB {
        format!("{:.2} GB", b / GB)
    } else if b >= MB {
        format!("{:.1} MB", b / MB)
    } else if b >= KB {
        format!("{:.0} KB", b / KB)
    } else {
        format!("{bytes} B")
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn embedded_manifest_is_valid_and_unique() {
        let parsed: Manifest = serde_json::from_str(EMBEDDED_MANIFEST).expect("valid json");
        assert!(!parsed.apps.is_empty());
        let mut seen = std::collections::HashSet::new();
        for app in &parsed.apps {
            assert!(!app.id.is_empty(), "app id must not be empty");
            assert!(seen.insert(app.id.as_str()), "duplicate app id {}", app.id);
            assert!(!app.run_cmd.is_empty(), "empty run_cmd for {}", app.id);
        }
    }

    #[test]
    fn format_bytes_scales_units() {
        assert_eq!(format_bytes(512), "512 B");
        assert_eq!(format_bytes(2048), "2 KB");
        assert_eq!(format_bytes(3 * 1024 * 1024), "3.0 MB");
    }

    #[test]
    fn detects_portable_bundle_root_and_manifest_in_apps_dir() {
        let base = std::env::temp_dir().join(format!(
            "allgui_portable_test_{}",
            std::process::id()
        ));
        let _ = fs::remove_dir_all(&base);
        fs::create_dir_all(base.join("apps").join("cgui")).expect("create cgui dir");
        fs::create_dir_all(base.join("apps").join("fluttergui")).expect("create flutter dir");
        let subset_manifest = r#"{
  "apps": [
    {
      "id": "cgui",
      "name": "cgui",
      "language": "C17",
      "framework": "Win32",
      "cwd": "apps/cgui",
      "binaryPath": "cgui.exe",
      "buildCmd": null,
      "runCmd": "cgui.exe",
      "env": {}
    },
    {
      "id": "fluttergui",
      "name": "fluttergui",
      "language": "Dart",
      "framework": "Flutter",
      "cwd": "apps/fluttergui",
      "binaryPath": "fluttergui.exe",
      "buildCmd": null,
      "runCmd": "fluttergui.exe",
      "env": {}
    }
  ]
}"#;
        fs::write(base.join("apps").join("apps.json"), subset_manifest).expect("write manifest");

        assert!(is_valid_portable_root(&base));
        assert!(is_valid_repo_root(&base));
        let (manifest, source) = load_manifest(Some(&base)).expect("load portable manifest");
        assert_eq!(manifest.apps.len(), 2);
        assert!(source.ends_with(&format!("apps{}apps.json", std::path::MAIN_SEPARATOR)));

        let _ = fs::remove_dir_all(&base);
    }

    #[test]
    fn detects_extensible_repo_root_from_manifest() {
        let base = std::env::temp_dir().join(format!(
            "allgui_extensible_repo_test_{}",
            std::process::id()
        ));
        let _ = fs::remove_dir_all(&base);
        fs::create_dir_all(base.join("launcher")).expect("create launcher dir");
        fs::create_dir_all(base.join("reactnativegui")).expect("create rn dir");
        let repo_manifest = r#"{
  "apps": [
    {
      "id": "reactnativegui",
      "name": "reactnativegui",
      "language": "TypeScript",
      "framework": "React Native Windows",
      "cwd": "reactnativegui",
      "binaryPath": "reactnativegui.exe",
      "buildCmd": null,
      "runCmd": "reactnativegui.exe",
      "env": {}
    }
  ]
}"#;
        fs::write(base.join("launcher").join("apps.json"), repo_manifest).expect("write manifest");

        assert!(!is_valid_portable_root(&base));
        assert!(is_valid_repo_root(&base));

        let _ = fs::remove_dir_all(&base);
    }
}
