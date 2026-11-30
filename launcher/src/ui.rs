use std::time::Duration;

use eframe::egui::{
    self, Align, Color32, CornerRadius, FontId, Frame, Layout, Margin, Pos2, Rect, RichText,
    ScrollArea, Sense, Stroke, Vec2,
};

use crate::manager::{LauncherManager, LogStream, RunState};
use crate::manifest::{format_bytes, BuildStatus};

const BG_DARK: Color32 = Color32::from_rgb(11, 12, 15);        // #0B0C0F
const SURFACE: Color32 = Color32::from_rgb(19, 20, 24);        // #131418
const SURFACE_ELEVATED: Color32 = Color32::from_rgb(27, 30, 38);
const BORDER: Color32 = Color32::from_rgb(40, 44, 56);
const CRIMSON: Color32 = Color32::from_rgb(201, 35, 32);       // #C92320
const CRIMSON_BRIGHT: Color32 = Color32::from_rgb(229, 57, 53); // #E53935
const CRIMSON_DARK: Color32 = Color32::from_rgb(155, 21, 19);  // #9B1513
const AMBER: Color32 = Color32::from_rgb(255, 193, 7);         // #FFC107
const TEXT_PRIMARY: Color32 = Color32::from_rgb(241, 244, 249);
const TEXT_MUTED: Color32 = Color32::from_rgb(152, 160, 179);
const EMERALD: Color32 = Color32::from_rgb(34, 197, 94);
const SKY: Color32 = Color32::from_rgb(56, 189, 248);
const CORAL: Color32 = Color32::from_rgb(248, 113, 113);

pub struct LauncherApp {
    manager: LauncherManager,
    selected_id: String,
    search: String,
    auto_scroll: bool,
    style_configured: bool,
}

impl LauncherApp {
    pub fn new() -> Self {
        let manager = LauncherManager::new();
        let selected_id = manager
            .apps
            .first()
            .map(|a| a.spec.id.clone())
            .unwrap_or_default();
        Self {
            manager,
            selected_id,
            search: String::new(),
            auto_scroll: true,
            style_configured: false,
        }
    }

    fn configure_style(&mut self, ctx: &egui::Context) {
        if self.style_configured {
            return;
        }
        self.style_configured = true;
        let mut style = (*ctx.style()).clone();
        style.visuals = egui::Visuals::dark();
        style.visuals.window_fill = BG_DARK;
        style.visuals.panel_fill = BG_DARK;
        style.visuals.extreme_bg_color = Color32::from_rgb(8, 9, 12);
        style.visuals.faint_bg_color = SURFACE;
        style.visuals.widgets.noninteractive.bg_fill = SURFACE;
        style.visuals.widgets.noninteractive.fg_stroke = Stroke::new(1.0_f32, TEXT_PRIMARY);
        style.visuals.widgets.noninteractive.bg_stroke = Stroke::new(1.0_f32, BORDER);
        style.visuals.widgets.inactive.bg_fill = Color32::from_rgb(30, 34, 44);
        style.visuals.widgets.inactive.fg_stroke = Stroke::new(1.0_f32, TEXT_PRIMARY);
        style.visuals.widgets.inactive.bg_stroke = Stroke::new(1.0_f32, BORDER);
        style.visuals.widgets.hovered.bg_fill = Color32::from_rgb(42, 47, 60);
        style.visuals.widgets.hovered.fg_stroke = Stroke::new(1.0_f32, Color32::WHITE);
        style.visuals.widgets.active.bg_fill = Color32::from_rgb(52, 58, 74);
        style.visuals.selection.bg_fill = Color32::from_rgba_unmultiplied(255, 193, 7, 45);
        style.visuals.selection.stroke = Stroke::new(1.0_f32, AMBER);
        style.spacing.item_spacing = Vec2::new(8.0, 8.0);
        style.spacing.button_padding = Vec2::new(10.0, 6.0);
        ctx.set_style(style);
    }

    fn draw_crimson_header(&mut self, ui: &mut egui::Ui) {
        let desired_height = 68.0;
        let (rect, _) = ui.allocate_exact_size(
            Vec2::new(ui.available_width(), desired_height),
            Sense::hover(),
        );

        let painter = ui.painter_at(rect);
        painter.rect_filled(rect, CornerRadius::same(10), CRIMSON);
        // Subtle top specular and bottom shadow edge matching allgui chrome.
        painter.line_segment(
            [
                Pos2::new(rect.left() + 10.0, rect.top() + 1.5),
                Pos2::new(rect.right() - 10.0, rect.top() + 1.5),
            ],
            Stroke::new(2.0_f32, CRIMSON_BRIGHT),
        );
        painter.line_segment(
            [
                Pos2::new(rect.left() + 8.0, rect.bottom() - 1.5),
                Pos2::new(rect.right() - 8.0, rect.bottom() - 1.5),
            ],
            Stroke::new(2.0_f32, CRIMSON_DARK),
        );

        // Subtle 4-ring binder motif on the left-center top.
        for i in 0..4 {
            let cx = rect.left() + 26.0 + (i as f32) * 18.0;
            let grommet = Pos2::new(cx, rect.top() + 13.0);
            painter.circle_filled(grommet, 4.5, Color32::from_rgb(80, 12, 12));
            painter.rect_filled(
                Rect::from_center_size(Pos2::new(cx, rect.top() + 7.0), Vec2::new(5.0, 12.0)),
                CornerRadius::same(2),
                Color32::from_rgb(215, 222, 232),
            );
        }

        let content_rect = rect.shrink2(Vec2::new(16.0, 10.0));
        let mut child_ui = ui.new_child(egui::UiBuilder::new().max_rect(content_rect));
        child_ui.horizontal_centered(|ui| {
            ui.add_space(74.0);
            ui.vertical(|ui| {
                ui.label(
                    RichText::new("allgui Launcher")
                        .font(FontId::proportional(20.0))
                        .strong()
                        .color(Color32::WHITE),
                );
                let root_text = self
                    .manager
                    .repo_root
                    .as_ref()
                    .map(|p| p.display().to_string())
                    .unwrap_or_else(|| "Repo root not detected".to_string());
                ui.label(
                    RichText::new(root_text)
                        .font(FontId::monospace(11.5))
                        .color(Color32::from_rgb(255, 224, 224)),
                );
            });

            ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                if ui
                    .add(
                        egui::Button::new(
                            RichText::new("Browse Root...")
                                .color(Color32::WHITE)
                                .strong(),
                        )
                        .fill(CRIMSON_DARK)
                        .stroke(Stroke::new(1.0_f32, Color32::from_rgba_unmultiplied(255, 255, 255, 70)))
                        .corner_radius(CornerRadius::same(6)),
                    )
                    .clicked()
                {
                    if let Some(folder) = rfd::FileDialog::new().pick_folder() {
                        if let Err(err) = self.manager.set_repo_root(folder) {
                            self.manager.status_banner = Some(err);
                        } else if let Some(first) = self.manager.apps.first() {
                            self.selected_id = first.spec.id.clone();
                        }
                    }
                }

                let (ready, total, running) = self.manager.summary_counts();
                draw_header_chip(
                    ui,
                    &format!("{running} Running"),
                    if running > 0 { EMERALD } else { Color32::from_rgb(230, 230, 235) },
                );
                draw_header_chip(ui, &format!("{ready} / {total} Ready"), AMBER);
            });
        });
    }

    fn draw_toolbar(&mut self, ui: &mut egui::Ui) {
        Frame::new()
            .fill(SURFACE)
            .stroke(Stroke::new(1.0_f32, BORDER))
            .corner_radius(CornerRadius::same(8))
            .inner_margin(Margin::symmetric(10, 8))
            .show(ui, |ui| {
                ui.horizontal(|ui| {
                    ui.label(RichText::new("Filter:").color(TEXT_MUTED));
                    ui.add(
                        egui::TextEdit::singleline(&mut self.search)
                            .hint_text("Search name, language, or framework...")
                            .desired_width(250.0),
                    );
                    if !self.search.is_empty() && ui.small_button("×").clicked() {
                        self.search.clear();
                    }

                    ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                        let any_active = self
                            .manager
                            .apps
                            .iter()
                            .any(|a| matches!(a.run_state, RunState::Running | RunState::Building));

                        if ui
                            .add_enabled(
                                any_active,
                                egui::Button::new(
                                    RichText::new("Stop All").strong().color(Color32::WHITE),
                                )
                                .fill(CRIMSON)
                                .corner_radius(CornerRadius::same(6)),
                            )
                            .clicked()
                        {
                            self.manager.stop_all();
                        }

                        let any_running = self
                            .manager
                            .apps
                            .iter()
                            .any(|a| a.run_state == RunState::Running);
                        if ui
                            .add_enabled(
                                any_running,
                                egui::Button::new(RichText::new("Tile Windows").strong())
                                    .corner_radius(CornerRadius::same(6)),
                            )
                            .on_hover_text("Arrange all visible running 492x622 GUI popups side by side")
                            .clicked()
                        {
                            self.manager.tile_running_windows();
                        }

                        if ui
                            .add(
                                egui::Button::new(RichText::new("Refresh"))
                                    .corner_radius(CornerRadius::same(6)),
                            )
                            .clicked()
                        {
                            self.manager.refresh_binary_statuses();
                            self.manager.status_banner = Some("Refreshed binary statuses.".to_string());
                        }

                        if ui
                            .add(
                                egui::Button::new(RichText::new("Rebuild All"))
                                    .corner_radius(CornerRadius::same(6)),
                            )
                            .clicked()
                        {
                            self.manager.build_all();
                        }

                        if amber_button(ui, "Build All Missing").clicked() {
                            self.manager.build_all_missing();
                        }
                    });
                });
            });
    }

    fn draw_app_list(&mut self, ui: &mut egui::Ui) {
        let query = self.search.trim().to_lowercase();
        let mut actions: Vec<PendingAction> = Vec::new();

        ScrollArea::vertical()
            .id_salt("app_list_scroll")
            .auto_shrink([false, false])
            .show(ui, |ui| {
                for app in &self.manager.apps {
                    if !query.is_empty() {
                        let hay = format!(
                            "{} {} {}",
                            app.spec.name, app.spec.language, app.spec.framework
                        )
                        .to_lowercase();
                        if !hay.contains(&query) {
                            continue;
                        }
                    }

                    let selected = self.selected_id == app.spec.id;
                    let fill = if selected { SURFACE_ELEVATED } else { SURFACE };
                    let stroke = if selected {
                        Stroke::new(1.5_f32, AMBER)
                    } else {
                        Stroke::new(1.0_f32, BORDER)
                    };

                    let resp = Frame::new()
                        .fill(fill)
                        .stroke(stroke)
                        .corner_radius(CornerRadius::same(8))
                        .inner_margin(Margin::symmetric(12, 10))
                        .show(ui, |ui| {
                            ui.set_width(ui.available_width());
                            ui.horizontal(|ui| {
                                ui.vertical(|ui| {
                                    ui.horizontal(|ui| {
                                        ui.label(
                                            RichText::new(&app.spec.name)
                                                .font(FontId::proportional(15.5))
                                                .strong()
                                                .color(TEXT_PRIMARY),
                                        );
                                        draw_badge(ui, &app.spec.language, Color32::from_rgb(55, 65, 81), TEXT_PRIMARY);
                                        draw_build_badge(ui, app.build_status);
                                        draw_run_badge(ui, app.run_state);
                                    });
                                    ui.label(
                                        RichText::new(&app.spec.framework)
                                            .font(FontId::proportional(12.0))
                                            .color(TEXT_MUTED),
                                    );
                                    ui.horizontal(|ui| {
                                        let size_str = app
                                            .binary_size_bytes
                                            .map(format_bytes)
                                            .unwrap_or_else(|| {
                                                if app.spec.binary_path.is_none() {
                                                    "Script".to_string()
                                                } else {
                                                    "—".to_string()
                                                }
                                            });
                                        ui.label(
                                            RichText::new(format!("Bin: {size_str}"))
                                                .font(FontId::monospace(11.0))
                                                .color(TEXT_MUTED),
                                        );

                                        if app.run_state == RunState::Running {
                                            let ram_str = if app.ram_bytes > 0 {
                                                format_bytes(app.ram_bytes)
                                            } else {
                                                "…".to_string()
                                            };
                                            ui.label(
                                                RichText::new(format!("• RAM: {ram_str}"))
                                                    .font(FontId::monospace(11.0))
                                                    .color(SKY),
                                            );
                                            if let Some(ms) = app.startup_latency_ms {
                                                ui.label(
                                                    RichText::new(format!("• {ms} ms"))
                                                        .font(FontId::monospace(11.0))
                                                        .color(EMERALD),
                                                );
                                            }
                                        }
                                    });
                                });

                                ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                                    let is_active = matches!(
                                        app.run_state,
                                        RunState::Running | RunState::Building
                                    );

                                    if is_active {
                                        if ui
                                            .add(
                                                egui::Button::new(
                                                    RichText::new("Stop").color(Color32::WHITE).strong(),
                                                )
                                                .fill(CRIMSON)
                                                .corner_radius(CornerRadius::same(6)),
                                            )
                                            .clicked()
                                        {
                                            actions.push(PendingAction::Stop(app.spec.id.clone()));
                                        }
                                    } else {
                                        if app.build_status == BuildStatus::Missing {
                                            if amber_button(ui, "Build & Run").clicked() {
                                                actions.push(PendingAction::BuildAndRun(app.spec.id.clone()));
                                            }
                                        } else if amber_button(ui, "Run").clicked() {
                                            actions.push(PendingAction::Launch(app.spec.id.clone()));
                                        }

                                        if app.spec.build_cmd.is_some()
                                            && ui
                                                .add(
                                                    egui::Button::new("Build")
                                                        .corner_radius(CornerRadius::same(6)),
                                                )
                                                .clicked()
                                        {
                                            actions.push(PendingAction::Build(app.spec.id.clone()));
                                        }
                                    }
                                });
                            });
                        })
                        .response;

                    let card_click = ui.interact(
                        resp.rect,
                        ui.id().with(("select_card", &app.spec.id)),
                        Sense::click(),
                    );
                    if card_click.clicked() {
                        self.selected_id = app.spec.id.clone();
                    }
                    ui.add_space(2.0);
                }
            });

        for action in actions {
            match action {
                PendingAction::Launch(id) => {
                    self.selected_id = id.clone();
                    self.manager.launch_app(&id, false);
                }
                PendingAction::Build(id) => {
                    self.selected_id = id.clone();
                    self.manager.build_app(&id, false);
                }
                PendingAction::BuildAndRun(id) => {
                    self.selected_id = id.clone();
                    self.manager.build_app(&id, true);
                }
                PendingAction::Stop(id) => {
                    self.selected_id = id.clone();
                    self.manager.stop_app(&id);
                }
            }
        }
    }

    fn draw_detail_panel(&mut self, ui: &mut egui::Ui) {
        let Some(idx) = self.manager.app_index(&self.selected_id) else {
            ui.centered_and_justified(|ui| {
                ui.label(RichText::new("Select an implementation from the list.").color(TEXT_MUTED));
            });
            return;
        };

        let mut action: Option<DetailAction> = None;

        Frame::new()
            .fill(SURFACE)
            .stroke(Stroke::new(1.0_f32, BORDER))
            .corner_radius(CornerRadius::same(8))
            .inner_margin(Margin::same(14))
            .show(ui, |ui| {
                let app = &self.manager.apps[idx];
                ui.horizontal(|ui| {
                    ui.label(
                        RichText::new(&app.spec.name)
                            .font(FontId::proportional(19.0))
                            .strong()
                            .color(Color32::WHITE),
                    );
                    draw_badge(ui, &app.spec.language, Color32::from_rgb(55, 65, 81), TEXT_PRIMARY);
                    draw_build_badge(ui, app.build_status);
                    draw_run_badge(ui, app.run_state);
                });
                ui.label(RichText::new(&app.spec.framework).color(TEXT_MUTED));
                ui.add_space(6.0);

                // Metrics strip
                ui.columns(3, |cols| {
                    let bin_val = app
                        .binary_size_bytes
                        .map(format_bytes)
                        .unwrap_or_else(|| {
                            if app.spec.binary_path.is_none() {
                                "Interpreted".to_string()
                            } else {
                                "Not built".to_string()
                            }
                        });
                    metric_box(&mut cols[0], "Binary Size", &bin_val, TEXT_PRIMARY);

                    let ram_val = if app.run_state == RunState::Running && app.ram_bytes > 0 {
                        format_bytes(app.ram_bytes)
                    } else {
                        "—".to_string()
                    };
                    metric_box(&mut cols[1], "Live RAM (WS)", &ram_val, SKY);

                    let lat_val = app
                        .startup_latency_ms
                        .map(|ms| format!("{ms} ms ({} win)", app.window_count))
                        .unwrap_or_else(|| "—".to_string());
                    metric_box(&mut cols[2], "First Window", &lat_val, EMERALD);
                });

                ui.add_space(8.0);
                // Spec details
                Frame::new()
                    .fill(BG_DARK)
                    .stroke(Stroke::new(1.0_f32, BORDER))
                    .corner_radius(CornerRadius::same(6))
                    .inner_margin(Margin::same(10))
                    .show(ui, |ui| {
                        ui.set_width(ui.available_width());
                        kv_line(ui, "Directory", &app.spec.cwd);
                        kv_line(
                            ui,
                            "Binary",
                            app.spec.binary_path.as_deref().unwrap_or("(none — Python module)"),
                        );
                        kv_line(
                            ui,
                            "Build Cmd",
                            app.spec.build_cmd.as_deref().unwrap_or("(none)"),
                        );
                        kv_line(ui, "Run Cmd", &app.spec.run_cmd);
                        if !app.spec.env.is_empty() {
                            let env_str = app
                                .spec
                                .env
                                .iter()
                                .map(|(k, v)| format!("{k}={v}"))
                                .collect::<Vec<_>>()
                                .join(", ");
                            kv_line(ui, "Env", &env_str);
                        }
                    });

                ui.add_space(8.0);

                // Action buttons
                ui.horizontal(|ui| {
                    let is_active =
                        matches!(app.run_state, RunState::Running | RunState::Building);
                    if is_active {
                        if ui
                            .add(
                                egui::Button::new(
                                    RichText::new("Stop Process").color(Color32::WHITE).strong(),
                                )
                                .fill(CRIMSON)
                                .corner_radius(CornerRadius::same(6)),
                            )
                            .clicked()
                        {
                            action = Some(DetailAction::Stop);
                        }
                    } else {
                        if amber_button(ui, "Launch").clicked() {
                            action = Some(DetailAction::Launch);
                        }
                        if app.spec.build_cmd.is_some()
                            && ui
                                .add(
                                    egui::Button::new(if app.build_status == BuildStatus::Built {
                                        "Rebuild"
                                    } else {
                                        "Build"
                                    })
                                    .corner_radius(CornerRadius::same(6)),
                                )
                                .clicked()
                        {
                            action = Some(DetailAction::Build);
                        }
                    }
                    if ui
                        .add(
                            egui::Button::new("Open Folder")
                                .corner_radius(CornerRadius::same(6)),
                        )
                        .clicked()
                    {
                        action = Some(DetailAction::OpenFolder);
                    }
                });

                if app.pending_unbuilt_prompt {
                    ui.add_space(6.0);
                    Frame::new()
                        .fill(Color32::from_rgba_unmultiplied(255, 193, 7, 25))
                        .stroke(Stroke::new(1.0_f32, AMBER))
                        .corner_radius(CornerRadius::same(6))
                        .inner_margin(Margin::symmetric(10, 6))
                        .show(ui, |ui| {
                            ui.horizontal(|ui| {
                                ui.label(
                                    RichText::new("Binary missing on disk.")
                                        .color(AMBER)
                                        .strong(),
                                );
                                if amber_button(ui, "Build & Launch Now").clicked() {
                                    action = Some(DetailAction::BuildAndRun);
                                }
                                if ui.small_button("Dismiss").clicked() {
                                    action = Some(DetailAction::DismissPrompt);
                                }
                            });
                        });
                }

                ui.add_space(10.0);

                // Logs header
                ui.horizontal(|ui| {
                    ui.label(
                        RichText::new("Live Output Logs")
                            .strong()
                            .color(TEXT_PRIMARY),
                    );
                    ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                        if ui.small_button("Clear").clicked() {
                            action = Some(DetailAction::ClearLogs);
                        }
                        if ui.small_button("Copy").clicked() {
                            let joined = app
                                .logs
                                .iter()
                                .map(|l| l.text.as_str())
                                .collect::<Vec<_>>()
                                .join("\n");
                            ui.ctx().copy_text(joined);
                        }
                        ui.checkbox(&mut self.auto_scroll, "Auto-scroll");
                    });
                });

                Frame::new()
                    .fill(Color32::from_rgb(7, 8, 11))
                    .stroke(Stroke::new(1.0_f32, BORDER))
                    .corner_radius(CornerRadius::same(6))
                    .inner_margin(Margin::same(8))
                    .show(ui, |ui| {
                        let avail_h = ui.available_height().max(160.0);
                        ScrollArea::vertical()
                            .id_salt(("log_scroll", &app.spec.id))
                            .stick_to_bottom(self.auto_scroll)
                            .max_height(avail_h)
                            .auto_shrink([false, false])
                            .show(ui, |ui| {
                                if app.logs.is_empty() {
                                    ui.label(
                                        RichText::new("No build or runtime output yet.")
                                            .font(FontId::monospace(11.5))
                                            .color(TEXT_MUTED),
                                    );
                                } else {
                                    for line in &app.logs {
                                        let color = match line.stream {
                                            LogStream::Stdout => TEXT_PRIMARY,
                                            LogStream::Stderr => CORAL,
                                            LogStream::System => AMBER,
                                        };
                                        ui.label(
                                            RichText::new(&line.text)
                                                .font(FontId::monospace(11.5))
                                                .color(color),
                                        );
                                    }
                                }
                            });
                    });
            });

        if let Some(act) = action {
            let id = self.selected_id.clone();
            match act {
                DetailAction::Launch => self.manager.launch_app(&id, false),
                DetailAction::Build => self.manager.build_app(&id, false),
                DetailAction::BuildAndRun => self.manager.build_app(&id, true),
                DetailAction::Stop => self.manager.stop_app(&id),
                DetailAction::OpenFolder => self.manager.open_app_folder(&id),
                DetailAction::ClearLogs => {
                    if let Some(i) = self.manager.app_index(&id) {
                        self.manager.apps[i].logs.clear();
                    }
                }
                DetailAction::DismissPrompt => {
                    if let Some(i) = self.manager.app_index(&id) {
                        self.manager.apps[i].pending_unbuilt_prompt = false;
                    }
                }
            }
        }
    }
}

impl eframe::App for LauncherApp {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        self.configure_style(ctx);
        self.manager.poll();

        let any_active = self
            .manager
            .apps
            .iter()
            .any(|a| matches!(a.run_state, RunState::Building | RunState::Running));
        if any_active {
            ctx.request_repaint_after(Duration::from_millis(120));
        }

        egui::TopBottomPanel::bottom("status_footer")
            .frame(
                Frame::new()
                    .fill(SURFACE)
                    .stroke(Stroke::new(1.0_f32, BORDER))
                    .inner_margin(Margin::symmetric(12, 6)),
            )
            .show(ctx, |ui| {
                ui.horizontal(|ui| {
                    let msg = self
                        .manager
                        .status_banner
                        .as_deref()
                        .unwrap_or("Ready. Select any implementation to inspect, build, or launch.");
                    ui.label(RichText::new(msg).font(FontId::proportional(12.0)).color(TEXT_MUTED));
                    ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                        ui.label(
                            RichText::new(format!("Manifest: {}", self.manager.manifest_source))
                                .font(FontId::monospace(11.0))
                                .color(TEXT_MUTED),
                        );
                    });
                });
            });

        egui::CentralPanel::default()
            .frame(Frame::new().fill(BG_DARK).inner_margin(Margin::same(12)))
            .show(ctx, |ui| {
                self.draw_crimson_header(ui);
                ui.add_space(8.0);
                self.draw_toolbar(ui);
                ui.add_space(8.0);

                let total_w = ui.available_width();
                let left_w = (total_w * 0.55).max(460.0).min(total_w - 360.0);
                let avail_h = ui.available_height();

                ui.horizontal_top(|ui| {
                    ui.allocate_ui_with_layout(
                        Vec2::new(left_w, avail_h),
                        Layout::top_down(Align::Min),
                        |ui| self.draw_app_list(ui),
                    );
                    ui.add_space(6.0);
                    ui.allocate_ui_with_layout(
                        Vec2::new(ui.available_width(), avail_h),
                        Layout::top_down(Align::Min),
                        |ui| self.draw_detail_panel(ui),
                    );
                });
            });
    }

    fn on_exit(&mut self, _gl: Option<&eframe::glow::Context>) {
        self.manager.stop_all();
    }
}

enum PendingAction {
    Launch(String),
    Build(String),
    BuildAndRun(String),
    Stop(String),
}

enum DetailAction {
    Launch,
    Build,
    BuildAndRun,
    Stop,
    OpenFolder,
    ClearLogs,
    DismissPrompt,
}

fn amber_button(ui: &mut egui::Ui, text: &str) -> egui::Response {
    ui.add(
        egui::Button::new(RichText::new(text).color(SURFACE).strong())
            .fill(AMBER)
            .corner_radius(CornerRadius::same(6)),
    )
}

fn draw_header_chip(ui: &mut egui::Ui, label: &str, dot_color: Color32) {
    Frame::new()
        .fill(Color32::from_rgba_unmultiplied(11, 12, 15, 165))
        .stroke(Stroke::new(1.0_f32, Color32::from_rgba_unmultiplied(255, 255, 255, 50)))
        .corner_radius(CornerRadius::same(12))
        .inner_margin(Margin::symmetric(10, 4))
        .show(ui, |ui| {
            ui.horizontal(|ui| {
                let (dot_rect, _) = ui.allocate_exact_size(Vec2::splat(8.0), Sense::hover());
                ui.painter().circle_filled(dot_rect.center(), 3.5, dot_color);
                ui.label(
                    RichText::new(label)
                        .font(FontId::proportional(12.0))
                        .strong()
                        .color(Color32::WHITE),
                );
            });
        });
}

fn draw_badge(ui: &mut egui::Ui, text: &str, bg: Color32, fg: Color32) {
    Frame::new()
        .fill(bg)
        .corner_radius(CornerRadius::same(4))
        .inner_margin(Margin::symmetric(6, 2))
        .show(ui, |ui| {
            ui.label(RichText::new(text).font(FontId::proportional(11.0)).color(fg));
        });
}

fn draw_build_badge(ui: &mut egui::Ui, status: BuildStatus) {
    let (bg, fg) = match status {
        BuildStatus::Built => (Color32::from_rgba_unmultiplied(34, 197, 94, 38), EMERALD),
        BuildStatus::Ready => (Color32::from_rgba_unmultiplied(56, 189, 248, 38), SKY),
        BuildStatus::Missing => (Color32::from_rgba_unmultiplied(245, 158, 11, 40), AMBER),
    };
    draw_badge(ui, status.label(), bg, fg);
}

fn draw_run_badge(ui: &mut egui::Ui, state: RunState) {
    let (bg, fg) = match state {
        RunState::Stopped => (Color32::from_rgb(30, 33, 42), TEXT_MUTED),
        RunState::Building => (Color32::from_rgba_unmultiplied(255, 193, 7, 45), AMBER),
        RunState::Running => (Color32::from_rgba_unmultiplied(34, 197, 94, 48), EMERALD),
        RunState::Failed => (Color32::from_rgba_unmultiplied(239, 68, 68, 48), CORAL),
    };
    draw_badge(ui, state.label(), bg, fg);
}

fn metric_box(ui: &mut egui::Ui, label: &str, value: &str, accent: Color32) {
    Frame::new()
        .fill(BG_DARK)
        .stroke(Stroke::new(1.0_f32, BORDER))
        .corner_radius(CornerRadius::same(6))
        .inner_margin(Margin::symmetric(10, 6))
        .show(ui, |ui| {
            ui.set_width(ui.available_width());
            ui.label(
                RichText::new(label)
                    .font(FontId::proportional(11.0))
                    .color(TEXT_MUTED),
            );
            ui.label(
                RichText::new(value)
                    .font(FontId::monospace(13.0))
                    .strong()
                    .color(accent),
            );
        });
}

fn kv_line(ui: &mut egui::Ui, key: &str, val: &str) {
    ui.horizontal_wrapped(|ui| {
        ui.label(
            RichText::new(format!("{key}:"))
                .font(FontId::monospace(11.5))
                .color(TEXT_MUTED),
        );
        ui.label(
            RichText::new(val)
                .font(FontId::monospace(11.5))
                .color(TEXT_PRIMARY),
        );
    });
}
