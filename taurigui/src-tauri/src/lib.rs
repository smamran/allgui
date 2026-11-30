/// Entry point for the Tauri 2.0 application.
///
/// Window dimensions (`492x622`), `decorations: false`, `transparent: true`,
/// `shadow: false`, and non-resizability are configured declaratively in
/// `tauri.conf.json` and authorized in `capabilities/default.json`.
#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    tauri::Builder::default()
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}
