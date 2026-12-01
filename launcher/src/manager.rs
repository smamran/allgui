use std::collections::{HashSet, VecDeque};
use std::io::{BufRead, BufReader};
use std::os::windows::process::CommandExt;
use std::path::PathBuf;
use std::process::{Child, Command, Stdio};
use std::sync::mpsc::{self, Receiver, Sender};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

use crate::manifest::{
    inspect_binary, is_valid_repo_root, load_manifest, resolve_repo_root, AppSpec, BuildStatus,
};
use crate::win32::{
    collect_process_tree_pids, find_visible_windows, open_folder as win_open_folder,
    sum_working_set_bytes, terminate_pids, tile_windows, JobObject,
};

const CREATE_NO_WINDOW: u32 = 0x0800_0000;
const MAX_LOG_LINES: usize = 2000;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum RunState {
    Stopped,
    Building,
    Running,
    Failed,
}

impl RunState {
    pub fn label(self) -> &'static str {
        match self {
            RunState::Stopped => "Stopped",
            RunState::Building => "Building",
            RunState::Running => "Running",
            RunState::Failed => "Failed",
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum LogStream {
    Stdout,
    Stderr,
    System,
}

#[derive(Debug, Clone)]
pub struct LogLine {
    pub stream: LogStream,
    pub text: String,
}

pub enum BackendEvent {
    Log {
        app_id: String,
        stream: LogStream,
        text: String,
    },
    BuildFinished {
        app_id: String,
        success: bool,
        launch_after: bool,
        exit_code: Option<i32>,
    },
    ProcessExited {
        app_id: String,
        exit_code: Option<i32>,
    },
}

struct ActiveJob {
    root_pid: u32,
    job: Option<JobObject>,
    child: Arc<Mutex<Child>>,
    started_at: Instant,
    is_build: bool,
}

pub struct AppRuntime {
    pub spec: AppSpec,
    pub build_status: BuildStatus,
    pub binary_size_bytes: Option<u64>,
    pub resolved_binary_path: Option<PathBuf>,
    pub run_state: RunState,
    pub ram_bytes: u64,
    pub startup_latency_ms: Option<u128>,
    pub window_count: usize,
    pub logs: VecDeque<LogLine>,
    active: Option<ActiveJob>,
}

impl AppRuntime {
    fn new(spec: AppSpec) -> Self {
        Self {
            spec,
            build_status: BuildStatus::Missing,
            binary_size_bytes: None,
            resolved_binary_path: None,
            run_state: RunState::Stopped,
            ram_bytes: 0,
            startup_latency_ms: None,
            window_count: 0,
            logs: VecDeque::with_capacity(256),
            active: None,
        }
    }

    pub fn push_log(&mut self, stream: LogStream, line: String) {
        let cleaned = strip_ansi(&line);
        if self.logs.len() >= MAX_LOG_LINES {
            self.logs.pop_front();
        }
        self.logs.push_back(LogLine {
            stream,
            text: cleaned,
        });
    }
}

pub struct LauncherManager {
    pub repo_root: Option<PathBuf>,
    pub manifest_source: String,
    pub apps: Vec<AppRuntime>,
    pub status_banner: Option<String>,
    tx: Sender<BackendEvent>,
    rx: Receiver<BackendEvent>,
    last_poll: Instant,
}

impl LauncherManager {
    pub fn new() -> Self {
        let repo_root = resolve_repo_root();
        let (manifest, source) = match load_manifest(repo_root.as_deref()) {
            Ok(v) => v,
            Err(err) => {
                let (tx, rx) = mpsc::channel();
                return Self {
                    repo_root,
                    manifest_source: format!("Error: {err}"),
                    apps: Vec::new(),
                    status_banner: Some(err),
                    tx,
                    rx,
                    last_poll: Instant::now(),
                };
            }
        };

        let (tx, rx) = mpsc::channel();
        let mut mgr = Self {
            repo_root,
            manifest_source: source,
            apps: manifest.apps.into_iter().map(AppRuntime::new).collect(),
            status_banner: None,
            tx,
            rx,
            last_poll: Instant::now() - Duration::from_secs(1),
        };
        mgr.refresh_binary_statuses();
        mgr
    }

    pub fn set_repo_root(&mut self, new_root: PathBuf) -> Result<(), String> {
        if !is_valid_repo_root(&new_root) {
            return Err(format!(
                "{} does not appear to be an allgui repository root (expected the 13 GUI folders).",
                new_root.display()
            ));
        }
        self.stop_all();
        self.repo_root = Some(new_root.clone());
        if let Ok((manifest, source)) = load_manifest(Some(&new_root)) {
            self.manifest_source = source;
            self.apps = manifest.apps.into_iter().map(AppRuntime::new).collect();
        }
        self.refresh_binary_statuses();
        self.status_banner = Some(format!("Workspace set to {}", new_root.display()));
        Ok(())
    }

    pub fn refresh_binary_statuses(&mut self) {
        for app in &mut self.apps {
            let (status, size, path) = inspect_binary(self.repo_root.as_deref(), &app.spec);
            app.build_status = status;
            app.binary_size_bytes = size;
            app.resolved_binary_path = path;
        }
    }

    pub fn app_index(&self, app_id: &str) -> Option<usize> {
        self.apps.iter().position(|a| a.spec.id == app_id)
    }

    pub fn poll(&mut self) -> bool {
        let mut changed = false;

        while let Ok(ev) = self.rx.try_recv() {
            changed = true;
            match ev {
                BackendEvent::Log {
                    app_id,
                    stream,
                    text,
                } => {
                    if let Some(idx) = self.app_index(&app_id) {
                        self.apps[idx].push_log(stream, text);
                    }
                }
                BackendEvent::BuildFinished {
                    app_id,
                    success,
                    launch_after,
                    exit_code,
                } => {
                    if let Some(idx) = self.app_index(&app_id) {
                        let app = &mut self.apps[idx];
                        app.active = None;
                        app.ram_bytes = 0;
                        app.window_count = 0;
                        app.run_state = if success {
                            RunState::Stopped
                        } else {
                            RunState::Failed
                        };
                        app.push_log(
                            LogStream::System,
                            format!(
                                "Build {} (exit code: {:?})",
                                if success { "succeeded" } else { "failed" },
                                exit_code
                            ),
                        );
                    }
                    self.refresh_binary_statuses();
                    if success && launch_after {
                        self.launch_app(&app_id, false);
                    }
                }
                BackendEvent::ProcessExited { app_id, exit_code } => {
                    if let Some(idx) = self.app_index(&app_id) {
                        let app = &mut self.apps[idx];
                        app.active = None;
                        app.ram_bytes = 0;
                        app.window_count = 0;
                        app.run_state = match exit_code {
                            Some(0) | None => RunState::Stopped,
                            Some(_) => RunState::Failed,
                        };
                        app.push_log(
                            LogStream::System,
                            format!("Process exited (code: {:?})", exit_code),
                        );
                    }
                }
            }
        }

        let any_starting = self.apps.iter().any(|a| {
            a.active
                .as_ref()
                .is_some_and(|job| !job.is_build && a.startup_latency_ms.is_none())
        });
        let poll_interval = if any_starting {
            Duration::from_millis(25)
        } else {
            Duration::from_millis(300)
        };
        if self.last_poll.elapsed() >= poll_interval {
            self.last_poll = Instant::now();
            self.poll_metrics_and_windows();
            changed = true;
        }

        changed
    }

    fn poll_metrics_and_windows(&mut self) {
        let mut any_building = false;
        for app in &mut self.apps {
            let Some(active) = &app.active else {
                continue;
            };
            if active.is_build {
                any_building = true;
                continue;
            }
            let pids = active_pids(active);
            app.ram_bytes = sum_working_set_bytes(&pids);

            let windows = find_visible_windows(&pids);
            app.window_count = windows.len();
            if app.startup_latency_ms.is_none() && !windows.is_empty() {
                app.startup_latency_ms = Some(active.started_at.elapsed().as_millis());
            }
        }
        if !any_building {
            self.refresh_binary_statuses();
        }
    }

    pub fn build_app(&mut self, app_id: &str, launch_after: bool) {
        let Some(root) = self.repo_root.clone() else {
            self.status_banner = Some("Repository root not found. Please select the allgui folder.".to_string());
            return;
        };
        let Some(idx) = self.app_index(app_id) else {
            return;
        };

        if self.apps[idx].active.is_some() {
            return;
        }

        let Some(build_cmd) = self.apps[idx].spec.build_cmd.clone() else {
            if launch_after {
                self.launch_app(app_id, false);
            }
            return;
        };

        let cwd = root.join(&self.apps[idx].spec.cwd);
        let env = self.apps[idx].spec.env.clone();
        let app_id_owned = app_id.to_string();

        self.apps[idx].run_state = RunState::Building;
        self.apps[idx].push_log(LogStream::System, format!("$ {build_cmd}"));

        let mut cmd = build_shell_command(&build_cmd);
        cmd.current_dir(&cwd)
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());
        for (k, v) in env {
            cmd.env(k, v);
        }

        match spawn_managed(cmd) {
            Ok((child, job, root_pid)) => {
                let child_arc = Arc::new(Mutex::new(child));
                self.apps[idx].active = Some(ActiveJob {
                    root_pid,
                    job,
                    child: Arc::clone(&child_arc),
                    started_at: Instant::now(),
                    is_build: true,
                });
                spawn_io_and_waiter(app_id_owned, child_arc, self.tx.clone(), true, launch_after);
            }
            Err(err) => {
                self.apps[idx].run_state = RunState::Failed;
                self.apps[idx].push_log(LogStream::Stderr, format!("Failed to start build: {err}"));
            }
        }
    }

    pub fn build_all_missing(&mut self) {
        self.refresh_binary_statuses();
        let missing_ids: Vec<String> = self
            .apps
            .iter()
            .filter(|a| {
                a.build_status == BuildStatus::Missing
                    && a.spec.build_cmd.is_some()
                    && a.active.is_none()
            })
            .map(|a| a.spec.id.clone())
            .collect();

        if missing_ids.is_empty() {
            self.status_banner = Some("All buildable implementations are already built.".to_string());
            return;
        }
        self.status_banner = Some(format!("Building {} missing implementation(s)...", missing_ids.len()));
        for id in missing_ids {
            self.build_app(&id, false);
        }
    }

    pub fn build_all(&mut self) {
        let ids: Vec<String> = self
            .apps
            .iter()
            .filter(|a| a.spec.build_cmd.is_some() && a.active.is_none())
            .map(|a| a.spec.id.clone())
            .collect();
        self.status_banner = Some(format!("Rebuilding {} buildable implementation(s)...", ids.len()));
        for id in ids {
            self.build_app(&id, false);
        }
    }

    pub fn launch_app(&mut self, app_id: &str, auto_build_if_missing: bool) {
        let Some(root) = self.repo_root.clone() else {
            self.status_banner = Some("Repository root not found. Please select the allgui folder.".to_string());
            return;
        };
        self.refresh_binary_statuses();
        let Some(idx) = self.app_index(app_id) else {
            return;
        };

        if self.apps[idx].active.is_some() {
            return;
        }

        if self.apps[idx].build_status == BuildStatus::Missing {
            if auto_build_if_missing {
                self.build_app(app_id, true);
            } else {
                self.status_banner = Some(format!(
                    "{} is not built yet. Click 'Build & Run' to build and launch.",
                    self.apps[idx].spec.name
                ));
            }
            return;
        }

        let spec = self.apps[idx].spec.clone();
        let cwd = root.join(&spec.cwd);
        let parts = split_command_line(&spec.run_cmd);
        if parts.is_empty() {
            self.apps[idx].run_state = RunState::Failed;
            self.apps[idx].push_log(LogStream::Stderr, "Empty runCmd in apps.json".to_string());
            return;
        }

        let program_path = {
            let candidate = cwd.join(&parts[0]);
            if candidate.is_file() {
                candidate
            } else {
                PathBuf::from(&parts[0])
            }
        };

        self.apps[idx].startup_latency_ms = None;
        self.apps[idx].ram_bytes = 0;
        self.apps[idx].window_count = 0;
        self.apps[idx].run_state = RunState::Running;
        self.apps[idx].push_log(LogStream::System, format!("> {}", spec.run_cmd));

        let mut cmd = Command::new(&program_path);
        cmd.args(&parts[1..])
            .current_dir(&cwd)
            .stdout(Stdio::piped())
            .stderr(Stdio::piped())
            .creation_flags(CREATE_NO_WINDOW);
        for (k, v) in &spec.env {
            cmd.env(k, v);
        }

        match spawn_managed(cmd) {
            Ok((child, job, root_pid)) => {
                let child_arc = Arc::new(Mutex::new(child));
                self.apps[idx].active = Some(ActiveJob {
                    root_pid,
                    job,
                    child: Arc::clone(&child_arc),
                    started_at: Instant::now(),
                    is_build: false,
                });
                spawn_io_and_waiter(spec.id, child_arc, self.tx.clone(), false, false);
            }
            Err(err) => {
                self.apps[idx].run_state = RunState::Failed;
                self.apps[idx].push_log(
                    LogStream::Stderr,
                    format!("Failed to launch {}: {err}", program_path.display()),
                );
            }
        }
    }

    pub fn stop_app(&mut self, app_id: &str) {
        let Some(idx) = self.app_index(app_id) else {
            return;
        };
        if let Some(active) = self.apps[idx].active.take() {
            terminate_active(active);
            self.apps[idx].run_state = RunState::Stopped;
            self.apps[idx].ram_bytes = 0;
            self.apps[idx].window_count = 0;
            self.apps[idx].push_log(LogStream::System, "Stopped by user.".to_string());
        }
    }

    pub fn stop_all(&mut self) {
        let mut stopped = 0usize;
        for app in &mut self.apps {
            if let Some(active) = app.active.take() {
                terminate_active(active);
                app.run_state = RunState::Stopped;
                app.ram_bytes = 0;
                app.window_count = 0;
                app.push_log(LogStream::System, "Stopped (Stop All).".to_string());
                stopped += 1;
            }
        }
        if stopped > 0 {
            self.status_banner = Some(format!("Stopped {stopped} running task(s)."));
        }
    }

    pub fn tile_running_windows(&mut self) {
        let mut all_hwnds: Vec<isize> = Vec::new();
        let mut seen_hwnds: HashSet<isize> = HashSet::new();
        for app in &self.apps {
            if let Some(active) = &app.active {
                if active.is_build {
                    continue;
                }
                let pids = active_pids(active);
                for hwnd in find_visible_windows(&pids) {
                    if seen_hwnds.insert(hwnd) {
                        all_hwnds.push(hwnd);
                    }
                }
            }
        }

        if all_hwnds.is_empty() {
            self.status_banner = Some("No visible running GUI popup windows found to tile.".to_string());
            return;
        }

        match tile_windows(&all_hwnds) {
            Ok(moved) => {
                self.status_banner = Some(format!("Tiled {moved} running GUI window(s)."));
            }
            Err(err) => {
                self.status_banner = Some(format!("Tile failed: {err}"));
            }
        }
    }

    pub fn open_app_folder(&mut self, app_id: &str) {
        let Some(root) = &self.repo_root else {
            self.status_banner = Some("Repository root not set.".to_string());
            return;
        };
        let Some(idx) = self.app_index(app_id) else {
            return;
        };
        let folder = root.join(&self.apps[idx].spec.cwd);
        if let Err(err) = win_open_folder(&folder) {
            self.status_banner = Some(err);
        }
    }

    pub fn summary_counts(&self) -> (usize, usize, usize) {
        let total = self.apps.len();
        let ready = self
            .apps
            .iter()
            .filter(|a| a.build_status != BuildStatus::Missing)
            .count();
        let running = self
            .apps
            .iter()
            .filter(|a| a.run_state == RunState::Running)
            .count();
        (ready, total, running)
    }
}

impl Drop for LauncherManager {
    fn drop(&mut self) {
        self.stop_all();
    }
}

fn active_pids(active: &ActiveJob) -> HashSet<u32> {
    let mut set = collect_process_tree_pids(active.root_pid);
    if let Some(job) = &active.job {
        for pid in job.pids() {
            set.insert(pid);
        }
    }
    set
}

fn terminate_active(active: ActiveJob) {
    let tree = active_pids(&active);
    if let Some(job) = active.job {
        job.terminate();
        drop(job);
    }
    terminate_pids(&tree);
    if let Ok(mut guard) = active.child.lock() {
        let _ = guard.kill();
        let _ = guard.wait();
    }
}

fn spawn_managed(mut cmd: Command) -> Result<(Child, Option<JobObject>, u32), String> {
    let child = cmd.spawn().map_err(|e| format!("{e}"))?;
    let root_pid = child.id();
    let job = match JobObject::new() {
        Ok(job) => {
            if job.assign_child(&child).is_ok() {
                Some(job)
            } else {
                None
            }
        }
        Err(_) => None,
    };
    Ok((child, job, root_pid))
}

fn spawn_io_and_waiter(
    app_id: String,
    child_arc: Arc<Mutex<Child>>,
    tx: Sender<BackendEvent>,
    is_build: bool,
    launch_after: bool,
) {
    let (stdout_opt, stderr_opt) = {
        let mut guard = child_arc.lock().unwrap();
        (guard.stdout.take(), guard.stderr.take())
    };

    if let Some(stdout) = stdout_opt {
        let tx_out = tx.clone();
        let id_out = app_id.clone();
        std::thread::spawn(move || {
            let reader = BufReader::new(stdout);
            for line in reader.lines().map_while(Result::ok) {
                let _ = tx_out.send(BackendEvent::Log {
                    app_id: id_out.clone(),
                    stream: LogStream::Stdout,
                    text: line,
                });
            }
        });
    }

    if let Some(stderr) = stderr_opt {
        let tx_err = tx.clone();
        let id_err = app_id.clone();
        std::thread::spawn(move || {
            let reader = BufReader::new(stderr);
            for line in reader.lines().map_while(Result::ok) {
                let _ = tx_err.send(BackendEvent::Log {
                    app_id: id_err.clone(),
                    stream: LogStream::Stderr,
                    text: line,
                });
            }
        });
    }

    std::thread::spawn(move || {
        loop {
            let status_res = {
                let mut guard = child_arc.lock().unwrap();
                guard.try_wait()
            };
            match status_res {
                Ok(Some(status)) => {
                    let code = status.code();
                    if is_build {
                        let _ = tx.send(BackendEvent::BuildFinished {
                            app_id,
                            success: status.success(),
                            launch_after,
                            exit_code: code,
                        });
                    } else {
                        let _ = tx.send(BackendEvent::ProcessExited {
                            app_id,
                            exit_code: code,
                        });
                    }
                    break;
                }
                Ok(None) => {
                    std::thread::sleep(Duration::from_millis(120));
                }
                Err(_) => {
                    if is_build {
                        let _ = tx.send(BackendEvent::BuildFinished {
                            app_id,
                            success: false,
                            launch_after: false,
                            exit_code: None,
                        });
                    } else {
                        let _ = tx.send(BackendEvent::ProcessExited {
                            app_id,
                            exit_code: None,
                        });
                    }
                    break;
                }
            }
        }
    });
}

fn build_shell_command(command: &str) -> Command {
    let mut cmd = Command::new("cmd");
    // Use /S /C with raw_arg so cmd.exe strips only the outer quotes and
    // does not receive CRT-escaped \" sequences around inner quoted flags.
    cmd.args(["/S", "/C"])
        .raw_arg(format!("\"{command}\""))
        .creation_flags(CREATE_NO_WINDOW);
    cmd
}

fn split_command_line(cmd: &str) -> Vec<String> {
    let mut args = Vec::new();
    let mut current = String::new();
    let mut in_quotes = false;

    for ch in cmd.chars() {
        match ch {
            '"' => in_quotes = !in_quotes,
            c if c.is_whitespace() && !in_quotes => {
                if !current.is_empty() {
                    args.push(std::mem::take(&mut current));
                }
            }
            c => current.push(c),
        }
    }
    if !current.is_empty() {
        args.push(current);
    }
    args
}

/// Strips ANSI escape sequences (CSI and OSC) so build/runtime logs stay readable.
pub fn strip_ansi(input: &str) -> String {
    let mut out = String::with_capacity(input.len());
    let mut chars = input.chars().peekable();
    while let Some(c) = chars.next() {
        if c == '\x1b' {
            match chars.peek().copied() {
                Some('[') => {
                    chars.next();
                    for nc in chars.by_ref() {
                        if ('@'..='~').contains(&nc) {
                            break;
                        }
                    }
                }
                Some(']') => {
                    chars.next();
                    while let Some(nc) = chars.next() {
                        if nc == '\x07' {
                            break;
                        }
                        if nc == '\x1b' && chars.peek() == Some(&'\\') {
                            chars.next();
                            break;
                        }
                    }
                }
                _ => {}
            }
        } else if c != '\r' {
            out.push(c);
        }
    }
    out
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn strip_ansi_removes_color_codes() {
        let raw = "\x1b[32mOK\x1b[0m build \x1b[1;33mdone\x1b[0m";
        assert_eq!(strip_ansi(raw), "OK build done");
    }

    #[test]
    fn split_command_line_handles_quotes() {
        let parts = split_command_line("\"my dir\\app.exe\" --flag \"hello world\"");
        assert_eq!(parts, vec!["my dir\\app.exe", "--flag", "hello world"]);
    }

    #[test]
    fn build_shell_command_preserves_inner_quotes() {
        let output = build_shell_command(r#"echo "-H=windowsgui" && echo ok"#)
            .output()
            .expect("cmd should run");
        assert!(output.status.success());
        let stdout = String::from_utf8_lossy(&output.stdout);
        let lines: Vec<&str> = stdout.lines().map(|l| l.trim()).collect();
        assert_eq!(lines, vec!["\"-H=windowsgui\"", "ok"]);
    }
}
