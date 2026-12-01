#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod manager;
mod manifest;
mod ui;
mod win32;

use std::sync::Arc;

use eframe::egui;
use ui::LauncherApp;

fn build_app_icon() -> egui::IconData {
    let rgba = include_bytes!("../assets/allgui-launcher-64.rgba").to_vec();
    egui::IconData {
        rgba,
        width: 64,
        height: 64,
    }
}

fn run_cli_verify(run_apps: bool) -> i32 {
    use manager::LauncherManager;
    use manifest::format_bytes;
    use std::time::{Duration, Instant};

    let mut mgr = LauncherManager::new();
    println!(
        "RepoRoot: {}",
        mgr.repo_root
            .as_ref()
            .map(|p| p.display().to_string())
            .unwrap_or_else(|| "NONE".to_string())
    );
    println!("Manifest: {}", mgr.manifest_source);
    let (ready, total, _) = mgr.summary_counts();
    println!("Summary: {ready}/{total} Ready/Built");

    for app in &mgr.apps {
        let sz = app
            .binary_size_bytes
            .map(format_bytes)
            .unwrap_or_else(|| "-".to_string());
        println!(
            "  - {:14} | {:14} | {:7} | {}",
            app.spec.id,
            app.spec.language,
            app.build_status.label(),
            sz
        );
    }

    if mgr.repo_root.is_none() || mgr.apps.is_empty() {
        eprintln!("Verification failed: expected valid repo/portable root and at least 1 app.");
        return 1;
    }

    if run_apps {
        let preferred = ["cgui", "gogui", "pygui"];
        let mut targets: Vec<String> = preferred
            .iter()
            .filter(|id| mgr.app_index(id).is_some())
            .map(|id| (*id).to_string())
            .collect();
        if targets.is_empty() {
            targets = mgr.apps.iter().take(3).map(|a| a.spec.id.clone()).collect();
        }
        for id in &targets {
            mgr.launch_app(id, false);
        }

        let deadline = Instant::now() + Duration::from_secs(5);
        while Instant::now() < deadline {
            mgr.poll();
            let all_measured = targets.iter().all(|id| {
                mgr.app_index(id)
                    .map(|i| {
                        let a = &mgr.apps[i];
                        a.ram_bytes > 0 && a.window_count > 0
                    })
                    .unwrap_or(false)
            });
            if all_measured {
                break;
            }
            std::thread::sleep(Duration::from_millis(150));
        }

        mgr.tile_running_windows();
        println!("TileResult: {}", mgr.status_banner.as_deref().unwrap_or("none"));
        for id in &targets {
            if let Some(i) = mgr.app_index(id) {
                let a = &mgr.apps[i];
                println!(
                    "  Running {:8} | state={:?} | ram={} | windows={} | latency={:?}ms",
                    id,
                    a.run_state,
                    format_bytes(a.ram_bytes),
                    a.window_count,
                    a.startup_latency_ms
                );
            }
        }
        mgr.stop_all();
        std::thread::sleep(Duration::from_millis(250));
        mgr.poll();
        let (_, _, running_after) = mgr.summary_counts();
        println!("RunningAfterStopAll: {running_after}");
        if running_after != 0 {
            eprintln!("Expected 0 running apps after stop_all");
            return 2;
        }
    }

    0
}

fn run_cli_benchmark() -> i32 {
    use manager::{LauncherManager, RunState};
    use manifest::format_bytes;
    use std::time::{Duration, Instant};

    let mut mgr = LauncherManager::new();
    let ids: Vec<String> = mgr.apps.iter().map(|a| a.spec.id.clone()).collect();
    if ids.is_empty() {
        eprintln!("No apps in manifest.");
        return 1;
    }

    println!(
        "Benchmarking {} apps in {}",
        ids.len(),
        mgr.repo_root
            .as_ref()
            .map(|p| p.display().to_string())
            .unwrap_or_else(|| "NONE".to_string())
    );
    println!("{:<15} | {:>9} | {:>9} | {:>10} | {}", "App", "Run 1", "Run 2", "RAM", "Status");
    println!("{}", "-".repeat(66));

    let measure_once = |mgr: &mut LauncherManager, id: &str| -> (Option<u128>, u64, RunState) {
        mgr.launch_app(id, false);
        let deadline = Instant::now() + Duration::from_secs(20);
        let mut latency = None;
        let mut ram = 0u64;
        let mut state = RunState::Stopped;
        while Instant::now() < deadline {
            mgr.poll();
            if let Some(idx) = mgr.app_index(id) {
                let a = &mgr.apps[idx];
                state = a.run_state;
                if a.ram_bytes > 0 {
                    ram = a.ram_bytes;
                }
                if let Some(ms) = a.startup_latency_ms {
                    latency = Some(ms);
                    break;
                }
                if a.run_state == RunState::Failed || a.run_state == RunState::Stopped {
                    break;
                }
            }
            std::thread::sleep(Duration::from_millis(20));
        }
        mgr.stop_app(id);
        std::thread::sleep(Duration::from_millis(200));
        mgr.poll();
        (latency, ram, state)
    };

    let mut slow_count = 0usize;
    for id in &ids {
        let (r1, ram1, st1) = measure_once(&mut mgr, id);
        let (r2, ram2, st2) = measure_once(&mut mgr, id);
        let fmt_ms = |v: Option<u128>| v.map(|m| format!("{m} ms")).unwrap_or_else(|| "TIMEOUT".to_string());
        let ram = ram2.max(ram1);
        let status = if r1.is_none() || r2.is_none() {
            format!("FAIL ({st1:?}/{st2:?})")
        } else if r2.unwrap_or(9999) > 1000 {
            slow_count += 1;
            "SLOW (>1s)".to_string()
        } else {
            "OK (<=1s)".to_string()
        };
        println!(
            "{:<15} | {:>9} | {:>9} | {:>10} | {}",
            id,
            fmt_ms(r1),
            fmt_ms(r2),
            format_bytes(ram),
            status
        );
    }

    println!("Slow (>1000ms on Run 2): {slow_count}");
    0
}

fn main() -> eframe::Result<()> {
    let args: Vec<String> = std::env::args().collect();
    if args.iter().any(|a| a == "--benchmark") {
        std::process::exit(run_cli_benchmark());
    }
    if args.iter().any(|a| a == "--verify" || a == "--verify-run") {
        let code = run_cli_verify(args.iter().any(|a| a == "--verify-run"));
        std::process::exit(code);
    }

    let options = eframe::NativeOptions {
        viewport: egui::ViewportBuilder::default()
            .with_title("allgui Launcher")
            .with_inner_size([1180.0, 760.0])
            .with_min_inner_size([880.0, 560.0])
            .with_icon(Arc::new(build_app_icon())),
        ..Default::default()
    };

    eframe::run_native(
        "allgui Launcher",
        options,
        Box::new(|_cc| Ok(Box::new(LauncherApp::new()))),
    )
}
