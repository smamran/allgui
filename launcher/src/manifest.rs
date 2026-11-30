use serde::{Deserialize, Serialize};
use std::collections::BTreeMap;
use std::fs;
use std::path::{Path, PathBuf};

const EMBEDDED_MANIFEST: &str = include_str!("../apps.json");

const EXPECTED_APP_DIRS: &[&str] = &[
    "cgui",
    "cppgui",
    "dotgui",
    "dotwinformgui",
    "dotwinuigui",
    "dotwpfgui",
    "electrongui",
    "gogui",
    "javagui",
    "pygui",
    "qtgui",
    "rustgui",
    "taurigui",
];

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

/// Checks whether a directory looks like the `allgui` repository root.
pub fn is_valid_repo_root(path: &Path) -> bool {
    if !path.is_dir() {
        return false;
    }
    let count = EXPECTED_APP_DIRS
        .iter()
        .filter(|dir| path.join(dir).is_dir())
        .count();
    count >= 11
}

/// Automatically locates the `allgui` repository root from CWD or executable ancestors.
pub fn resolve_repo_root() -> Option<PathBuf> {
    if let Ok(cwd) = std::env::current_dir() {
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

/// Loads `apps.json` from `<repo_root>/launcher/apps.json` or `<exe_dir>/apps.json`,
/// falling back to the compile-time embedded manifest.
pub fn load_manifest(repo_root: Option<&Path>) -> Result<(Manifest, String), String> {
    let mut candidates = Vec::new();
    if let Some(root) = repo_root {
        candidates.push(root.join("launcher").join("apps.json"));
    }
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            candidates.push(dir.join("apps.json"));
        }
    }
    if let Ok(cwd) = std::env::current_dir() {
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
    fn embedded_manifest_has_13_apps() {
        let parsed: Manifest = serde_json::from_str(EMBEDDED_MANIFEST).expect("valid json");
        assert_eq!(parsed.apps.len(), 13);
        let ids: Vec<&str> = parsed.apps.iter().map(|a| a.id.as_str()).collect();
        for expected in EXPECTED_APP_DIRS {
            assert!(ids.contains(expected), "missing {expected}");
        }
    }

    #[test]
    fn format_bytes_scales_units() {
        assert_eq!(format_bytes(512), "512 B");
        assert_eq!(format_bytes(2048), "2 KB");
        assert_eq!(format_bytes(3 * 1024 * 1024), "3.0 MB");
    }
}
