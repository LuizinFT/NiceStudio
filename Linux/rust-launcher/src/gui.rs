use crate::core::{self, AppResult, CPU_LIMIT_DEFAULT, CpuReport};
use eframe::egui;
use serde_json::Value;
#[cfg(target_os = "linux")]
use std::fs;
use std::path::PathBuf;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc::{self, Receiver};
use std::thread::{self, JoinHandle};
use std::time::Duration;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Language {
    Portuguese,
    Japanese,
}

impl Language {
    fn from_config(value: Option<&str>) -> Self {
        if value == Some("ja") {
            Self::Japanese
        } else {
            Self::Portuguese
        }
    }

    fn code(self) -> &'static str {
        if self == Self::Japanese { "ja" } else { "pt" }
    }

    fn text(self, portuguese: &'static str, japanese: &'static str) -> &'static str {
        if self == Self::Japanese {
            japanese
        } else {
            portuguese
        }
    }
}

struct NiceStudioApp {
    language: Language,
    active_tab: usize,
    prefix: String,
    package: String,
    vinegar_command: String,
    detected: String,
    cpu_enabled: bool,
    cpu_limit: String,
    cpu_status: String,
    font_path: String,
    font_family: String,
    font_status: String,
    status: String,
    error_status: bool,
    busy: bool,
    task_rx: Option<Receiver<Result<String, String>>>,
    cpu_stop: Option<Arc<AtomicBool>>,
    cpu_thread: Option<JoinHandle<()>>,
    cpu_reports: Option<Receiver<CpuReport>>,
    cpu_result: Option<Receiver<Result<(), String>>>,
}

impl NiceStudioApp {
    fn new() -> Self {
        let config = core::load_config();
        let string = |key: &str| {
            config
                .get(key)
                .and_then(Value::as_str)
                .unwrap_or("")
                .to_string()
        };
        let language = Language::from_config(config.get("Language").and_then(Value::as_str));
        let prefix = string("Prefix");
        let prefix = if prefix.is_empty() {
            core::detect_prefix().map_or(String::new(), |path| path.display().to_string())
        } else {
            prefix
        };
        let cpu_limit = config
            .get("CpuLimitPercent")
            .and_then(Value::as_f64)
            .map(|value| value.to_string())
            .or_else(|| {
                let value = string("CpuLimitPercent");
                (!value.is_empty()).then_some(value)
            })
            .unwrap_or_else(|| CPU_LIMIT_DEFAULT.to_string());

        Self {
            language,
            active_tab: 0,
            prefix,
            package: string("LastPackage"),
            vinegar_command: string("VinegarCommand"),
            detected: core::describe_launchers(),
            cpu_enabled: config
                .get("CpuCapEnabled")
                .and_then(Value::as_bool)
                .unwrap_or(false),
            cpu_limit,
            cpu_status: language
                .text("Limite de CPU inativo.", "CPU制限は無効です。")
                .to_string(),
            font_path: string("FontFile"),
            font_family: string("FontFamily"),
            font_status: core::describe_applied_font(core::detect_prefix().as_deref()),
            status: language
                .text(
                    "Pronto. Selecione uma ação.",
                    "準備完了。操作を選択してください。",
                )
                .to_string(),
            error_status: false,
            busy: false,
            task_rx: None,
            cpu_stop: None,
            cpu_thread: None,
            cpu_reports: None,
            cpu_result: None,
        }
    }

    fn t(&self, portuguese: &'static str, japanese: &'static str) -> &'static str {
        self.language.text(portuguese, japanese)
    }

    fn persist(&mut self) {
        let mut config = core::load_config();
        let values = [
            ("Prefix", Value::String(self.prefix.trim().to_string())),
            (
                "LastPackage",
                Value::String(self.package.trim().to_string()),
            ),
            (
                "VinegarCommand",
                Value::String(self.vinegar_command.trim().to_string()),
            ),
            ("CpuCapEnabled", Value::Bool(self.cpu_enabled)),
            (
                "CpuLimitPercent",
                Value::String(self.cpu_limit.trim().to_string()),
            ),
            ("FontFile", Value::String(self.font_path.trim().to_string())),
            (
                "FontFamily",
                Value::String(self.font_family.trim().to_string()),
            ),
            ("Language", Value::String(self.language.code().to_string())),
        ];
        for (key, value) in values {
            if value.as_str().is_some_and(str::is_empty) {
                config.remove(key);
            } else {
                config.insert(key.to_string(), value);
            }
        }
        if let Err(problem) = core::save_config(&config) {
            self.status = problem.to_string();
            self.error_status = true;
        }
    }

    fn set_status(&mut self, message: impl Into<String>, is_error: bool) {
        self.status = message.into();
        self.error_status = is_error;
    }

    fn start_task<F>(&mut self, context: &egui::Context, task: F)
    where
        F: FnOnce() -> AppResult<String> + Send + 'static,
    {
        if self.busy {
            return;
        }
        self.persist();
        let (sender, receiver) = mpsc::channel();
        self.task_rx = Some(receiver);
        self.busy = true;
        self.error_status = false;
        self.status = self
            .t("Executando operação…", "処理を実行しています…")
            .to_string();
        thread::spawn(move || {
            let result = task().map_err(|problem| problem.to_string());
            let _ = sender.send(result);
        });
        context.request_repaint_after(Duration::from_millis(100));
    }

    fn poll_task(&mut self) {
        let result = self
            .task_rx
            .as_ref()
            .and_then(|receiver| receiver.try_recv().ok());
        if let Some(result) = result {
            self.task_rx = None;
            self.busy = false;
            match result {
                Ok(message) if message.starts_with("NiceStudio — diagnóstico avançado Linux") =>
                {
                    self.detected = message;
                    self.set_status(
                        self.t(
                            "Relatório de diagnóstico atualizado.",
                            "診断レポートを更新しました。",
                        ),
                        false,
                    );
                }
                Ok(message) => self.set_status(message, false),
                Err(message) => self.set_status(message, true),
            }
        }
    }

    fn start_cpu(&mut self) {
        if self
            .cpu_thread
            .as_ref()
            .is_some_and(|thread| !thread.is_finished())
        {
            self.cpu_status = self
                .t(
                    "O limite de CPU já está ativo.",
                    "CPU制限はすでに有効です。",
                )
                .to_string();
            return;
        }
        let limit = core::parse_limit(&self.cpu_limit, CPU_LIMIT_DEFAULT);
        self.cpu_limit = limit.to_string();
        let stop = Arc::new(AtomicBool::new(false));
        let worker_stop = Arc::clone(&stop);
        let (report_tx, report_rx) = mpsc::channel();
        let (result_tx, result_rx) = mpsc::channel();
        let worker = thread::spawn(move || {
            let result = core::cpu_cap_loop(limit, worker_stop, Some(report_tx))
                .map_err(|problem| problem.to_string());
            let _ = result_tx.send(result);
        });
        self.cpu_stop = Some(stop);
        self.cpu_thread = Some(worker);
        self.cpu_reports = Some(report_rx);
        self.cpu_result = Some(result_rx);
        self.cpu_status = self
            .t("Ativando limite de CPU…", "CPU制限を有効にしています…")
            .to_string();
        self.persist();
    }

    fn stop_cpu(&mut self) {
        if let Some(stop) = self.cpu_stop.take() {
            stop.store(true, Ordering::Relaxed);
        }
        if let Some(worker) = self.cpu_thread.take() {
            let _ = worker.join();
        }
        self.cpu_reports = None;
        self.cpu_result = None;
        self.cpu_status = self
            .t(
                "Limite de CPU parado. O Studio voltou a operar sem pausas.",
                "CPU制限を停止しました。Studioは通常どおり動作しています。",
            )
            .to_string();
    }

    fn poll_cpu(&mut self) {
        if let Some(receiver) = &self.cpu_reports {
            while let Ok(report) = receiver.try_recv() {
                self.cpu_status = self
                    .t(
                        "Studio: processos {count} · uso medido {usage:.1}% · pausa {pause} ms",
                        "Studio: {count} プロセス · CPU使用率 {usage:.1}% · 一時停止 {pause} ms",
                    )
                    .replace("{count}", &report.process_count.to_string())
                    .replace("{usage:.1}", &format!("{:.1}", report.usage_percent))
                    .replace("{pause}", &report.stopped_millis.to_string());
            }
        }
        let result = self
            .cpu_result
            .as_ref()
            .and_then(|receiver| receiver.try_recv().ok());
        if let Some(result) = result {
            self.cpu_result = None;
            self.cpu_reports = None;
            self.cpu_stop = None;
            self.cpu_thread = None;
            match result {
                Ok(()) => {
                    self.cpu_status = self
                        .t("Limite de CPU encerrado.", "CPU制限を終了しました。")
                        .to_string()
                }
                Err(problem) => {
                    self.cpu_status = format!("{} {problem}", self.t("Limite de CPU:", "CPU制限:"))
                }
            }
        }
    }

    fn choose_prefix(&mut self) {
        if let Some(path) = rfd::FileDialog::new()
            .set_title(self.t(
                "Selecione a pasta prefixes/studio do Vinegar",
                "Vinegarのprefixes/studioフォルダーを選択",
            ))
            .pick_folder()
        {
            self.prefix = path.display().to_string();
            self.font_status = core::describe_applied_font(Some(&path));
            self.persist();
        }
    }

    fn choose_package(&mut self) {
        if let Some(path) = rfd::FileDialog::new()
            .set_title(self.t(
                "Selecione o pacote exportado pelo NiceStudio",
                "NiceStudioからエクスポートしたパッケージを選択",
            ))
            .add_filter("Pacote NiceStudio", &["zip"])
            .pick_file()
        {
            self.package = path.display().to_string();
            self.persist();
        }
    }

    fn choose_font(&mut self) {
        if let Some(path) = rfd::FileDialog::new()
            .set_title(self.t("Selecione uma fonte TTF/OTF", "TTF/OTFフォントを選択"))
            .add_filter("Fontes TTF/OTF", &["ttf", "otf"])
            .pick_file()
        {
            self.font_path = path.display().to_string();
            if let Some(family) = core::font_family_from_file(&path) {
                self.font_family = family;
            }
            self.persist();
        }
    }

    fn with_prefix(&mut self) -> Result<PathBuf, String> {
        let value = self.prefix.trim();
        if value.is_empty() {
            return Err(self
                .t(
                    "Informe a pasta prefixes/studio do Vinegar.",
                    "Vinegarのprefixes/studioフォルダーを指定してください。",
                )
                .to_string());
        }
        Ok(PathBuf::from(value))
    }

    fn panel_frame() -> egui::Frame {
        egui::Frame::new()
            .fill(egui::Color32::from_rgb(20, 24, 33))
            .stroke(egui::Stroke::new(
                1.0_f32,
                egui::Color32::from_rgb(42, 49, 69),
            ))
            .corner_radius(egui::CornerRadius::same(12))
            .inner_margin(egui::Margin::same(18))
    }

    fn install_nicestudio_style(context: &egui::Context) {
        let mut style = (*context.style()).clone();
        let mut visuals = egui::Visuals::dark();

        let window = egui::Color32::from_rgb(14, 16, 22);
        let panel = egui::Color32::from_rgb(20, 24, 33);
        let panel_alt = egui::Color32::from_rgb(25, 30, 42);
        let card = egui::Color32::from_rgb(30, 35, 50);
        let card_hover = egui::Color32::from_rgb(38, 44, 63);
        let border = egui::Color32::from_rgb(42, 49, 69);
        let border_strong = egui::Color32::from_rgb(60, 70, 96);
        let text = egui::Color32::from_rgb(233, 236, 244);
        let muted = egui::Color32::from_rgb(142, 151, 173);
        let accent = egui::Color32::from_rgb(37, 99, 235);
        let accent_soft = egui::Color32::from_rgb(147, 197, 253);
        let input = egui::Color32::from_rgb(17, 21, 30);

        visuals.dark_mode = true;
        visuals.panel_fill = window;
        visuals.window_fill = panel;
        visuals.window_stroke = egui::Stroke::new(1.0_f32, border);
        visuals.extreme_bg_color = input;
        visuals.faint_bg_color = panel_alt;
        visuals.override_text_color = Some(text);
        visuals.weak_text_color = Some(muted);
        visuals.selection = egui::style::Selection {
            bg_fill: accent,
            stroke: egui::Stroke::new(1.0_f32, accent_soft),
        };

        visuals.widgets.noninteractive.bg_fill = panel;
        visuals.widgets.noninteractive.bg_stroke = egui::Stroke::new(1.0_f32, border);
        visuals.widgets.noninteractive.fg_stroke = egui::Stroke::new(1.0_f32, text);
        visuals.widgets.inactive.bg_fill = card;
        visuals.widgets.inactive.weak_bg_fill = card;
        visuals.widgets.inactive.bg_stroke = egui::Stroke::new(1.0_f32, border);
        visuals.widgets.inactive.fg_stroke = egui::Stroke::new(1.0_f32, text);
        visuals.widgets.inactive.corner_radius = egui::CornerRadius::same(8);
        visuals.widgets.hovered.bg_fill = card_hover;
        visuals.widgets.hovered.weak_bg_fill = card_hover;
        visuals.widgets.hovered.bg_stroke = egui::Stroke::new(1.0_f32, border_strong);
        visuals.widgets.hovered.fg_stroke = egui::Stroke::new(1.0_f32, egui::Color32::WHITE);
        visuals.widgets.hovered.corner_radius = egui::CornerRadius::same(8);
        visuals.widgets.active.bg_fill = accent;
        visuals.widgets.active.weak_bg_fill = accent;
        visuals.widgets.active.bg_stroke = egui::Stroke::new(1.0_f32, accent_soft);
        visuals.widgets.active.fg_stroke = egui::Stroke::new(1.0_f32, egui::Color32::WHITE);
        visuals.widgets.active.corner_radius = egui::CornerRadius::same(8);
        visuals.widgets.open = visuals.widgets.hovered;
        style.visuals = visuals;
        style.spacing.item_spacing = egui::vec2(11.0, 9.0);
        style.spacing.button_padding = egui::vec2(14.0, 8.0);
        style.spacing.interact_size = egui::vec2(40.0, 36.0);
        style.spacing.window_margin = egui::Margin::same(16);
        context.set_style(style);
    }

    fn render_welcome(&mut self, ui: &mut egui::Ui) {
        ui.add_space(22.0);
        ui.vertical_centered(|ui| {
            ui.label(
                egui::RichText::new(self.t("Bem-vindo", "ようこそ"))
                    .size(34.0)
                    .strong()
                    .color(egui::Color32::from_rgb(233, 236, 244)),
            );
            ui.add_space(7.0);
            ui.label(
                egui::RichText::new(self.t(
                    "Personalize o Roblox Studio com o NiceStudio.",
                    "NiceStudioでRoblox Studioをカスタマイズしましょう。",
                ))
                .size(14.0)
                .color(egui::Color32::from_rgb(142, 151, 173)),
            );
        });
        ui.add_space(28.0);

        egui::Frame::new()
            .fill(egui::Color32::from_rgb(20, 24, 33))
            .stroke(egui::Stroke::new(
                1.0_f32,
                egui::Color32::from_rgb(42, 49, 69),
            ))
            .corner_radius(egui::CornerRadius::same(14))
            .inner_margin(egui::Margin::same(22))
            .show(ui, |ui| {
                ui.label(
                    egui::RichText::new(self.t("COMECE POR AQUI", "ここから始めましょう"))
                        .size(10.0)
                        .strong()
                        .color(egui::Color32::from_rgb(147, 197, 253)),
                );
                ui.add_space(7.0);
                ui.label(
                    egui::RichText::new(self.t("O que deseja fazer?", "何をしますか？"))
                        .size(23.0)
                        .strong()
                        .color(egui::Color32::from_rgb(233, 236, 244)),
                );
                ui.label(
                    egui::RichText::new(self.t(
                        "Acesse rapidamente as ferramentas disponíveis nesta versão Linux.",
                        "Linux版で利用できるツールにすばやくアクセスできます。",
                    ))
                    .size(12.0)
                    .color(egui::Color32::from_rgb(142, 151, 173)),
                );
                ui.add_space(20.0);

                let cards = [
                    (
                        self.t("Cores Script", "スクリプトの色"),
                        self.t(
                            "Aplicar temas e cores do editor.",
                            "エディターのテーマと色を適用します。",
                        ),
                        1usize,
                    ),
                    (
                        self.t("Iniciar Studio", "Studioを起動"),
                        self.t(
                            "Abrir pelo Vinegar e gerenciar CPU.",
                            "Vinegarから起動し、CPUを管理します。",
                        ),
                        2usize,
                    ),
                    (
                        self.t("Fontes", "フォント"),
                        self.t(
                            "Aplicar ou restaurar fontes do Studio.",
                            "Studioのフォントを適用・復元します。",
                        ),
                        3usize,
                    ),
                ];

                ui.columns(3, |columns| {
                    for (column, (title, description, target)) in
                        columns.iter_mut().zip(cards.into_iter())
                    {
                        egui::Frame::new()
                            .fill(egui::Color32::from_rgb(30, 35, 50))
                            .stroke(egui::Stroke::new(
                                1.0_f32,
                                egui::Color32::from_rgb(42, 49, 69),
                            ))
                            .corner_radius(egui::CornerRadius::same(11))
                            .inner_margin(egui::Margin::same(14))
                            .show(column, |ui| {
                                ui.set_min_height(138.0);
                                ui.label(
                                    egui::RichText::new(title)
                                        .size(16.0)
                                        .strong()
                                        .color(egui::Color32::from_rgb(233, 236, 244)),
                                );
                                ui.add_space(7.0);
                                ui.label(
                                    egui::RichText::new(description)
                                        .size(11.0)
                                        .color(egui::Color32::from_rgb(142, 151, 173)),
                                );
                                ui.add_space(13.0);
                                let width = ui.available_width();
                                let response = ui.add_sized(
                                    egui::vec2(width, 38.0),
                                    egui::Button::new(
                                        egui::RichText::new(
                                            self.t("Abrir ferramenta", "ツールを開く"),
                                        )
                                        .strong()
                                        .color(egui::Color32::WHITE),
                                    )
                                    .fill(egui::Color32::from_rgb(37, 99, 235))
                                    .stroke(egui::Stroke::new(
                                        1.0_f32,
                                        egui::Color32::from_rgb(59, 130, 246),
                                    ))
                                    .corner_radius(egui::CornerRadius::same(8)),
                                );
                                if response.clicked() {
                                    self.active_tab = target;
                                }
                            });
                    }
                });
            });
        ui.add_space(14.0);
        ui.vertical_centered(|ui| {
            ui.label(
                egui::RichText::new(self.t(
                    "Interface nativa em Rust · Linux / Vinegar",
                    "Rustネイティブインターフェース · Linux / Vinegar",
                ))
                .size(10.0)
                .color(egui::Color32::from_rgb(98, 107, 130)),
            );
        });
    }

    fn render_header(&mut self, ui: &mut egui::Ui) {
        let previous_language = self.language;
        ui.horizontal(|ui| {
            egui::Frame::new()
                .fill(egui::Color32::from_rgb(37, 99, 235))
                .corner_radius(egui::CornerRadius::same(9))
                .inner_margin(egui::Margin::same(7))
                .show(ui, |ui| {
                    ui.label(
                        egui::RichText::new("N")
                            .size(19.0)
                            .strong()
                            .color(egui::Color32::WHITE),
                    );
                });
            ui.add_space(3.0);
            ui.vertical(|ui| {
                ui.label(
                    egui::RichText::new("NiceStudio")
                        .size(19.0)
                        .strong()
                        .color(egui::Color32::from_rgb(233, 236, 244)),
                );
                ui.label(
                    egui::RichText::new(self.t(
                        "Companheiro nativo em Rust para Linux / Vinegar",
                        "Linux / Vinegar向けRustネイティブコンパニオン",
                    ))
                    .size(10.5)
                    .color(egui::Color32::from_rgb(142, 151, 173)),
                );
            });
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                egui::ComboBox::from_id_salt("language")
                    .selected_text(if self.language == Language::Japanese {
                        "日本語"
                    } else {
                        "Português"
                    })
                    .width(116.0)
                    .show_ui(ui, |ui| {
                        ui.selectable_value(&mut self.language, Language::Portuguese, "Português");
                        ui.selectable_value(&mut self.language, Language::Japanese, "日本語");
                    });
            });
        });
        ui.add_space(7.0);
        ui.label(
            egui::RichText::new(self.t(
                "Aplica temas e cores do editor, gerencia fontes, inicia o Studio e monitora a CPU.",
                "テーマとスクリプトエディターの色、フォント、Studioの起動、CPU制限を管理します。",
            ))
            .size(11.5)
            .color(egui::Color32::from_rgb(142, 151, 173)),
        );
        ui.add_space(2.0);
        ui.separator();
        if previous_language != self.language {
            self.persist();
        }
    }

    fn render_tabs(&mut self, ui: &mut egui::Ui) {
        let labels = [
            self.t("Bem-vindo", "ようこそ"),
            self.t("Cores Script", "スクリプトの色"),
            self.t("Studio e CPU", "StudioとCPU"),
            self.t("Fontes", "フォント"),
        ];

        ui.horizontal(|ui| {
            for (index, label) in labels.into_iter().enumerate() {
                let selected = self.active_tab == index;
                let fill = if selected {
                    egui::Color32::from_rgb(38, 44, 63)
                } else {
                    egui::Color32::from_rgb(14, 16, 22)
                };
                let stroke = if selected {
                    egui::Stroke::new(1.0_f32, egui::Color32::from_rgb(60, 70, 96))
                } else {
                    egui::Stroke::new(1.0_f32, egui::Color32::TRANSPARENT)
                };
                let color = if selected {
                    egui::Color32::WHITE
                } else {
                    egui::Color32::from_rgb(142, 151, 173)
                };
                let response = ui.add(
                    egui::Button::new(egui::RichText::new(label).size(12.5).color(color).strong())
                        .fill(fill)
                        .stroke(stroke)
                        .corner_radius(egui::CornerRadius::same(7))
                        .min_size(egui::vec2(112.0, 36.0)),
                );
                if selected {
                    let indicator = egui::Rect::from_min_size(
                        egui::pos2(response.rect.left() + 12.0, response.rect.bottom() - 3.0),
                        egui::vec2((response.rect.width() - 24.0).max(20.0), 2.0),
                    );
                    ui.painter().rect_filled(
                        indicator,
                        egui::CornerRadius::ZERO,
                        egui::Color32::from_rgb(37, 99, 235),
                    );
                }
                if response.clicked() {
                    self.active_tab = index;
                }
            }
        });
        ui.add_space(4.0);
        ui.separator();
    }

    fn render_theme(&mut self, ui: &mut egui::Ui, context: &egui::Context) {
        ui.heading(self.t("Tema e cores dos scripts", "テーマとスクリプトの色"));
        ui.label(self.t(
            "Prefixo Wine do Vinegar (pasta prefixes/studio):",
            "VinegarのWineプレフィックス（prefixes/studioフォルダー）：",
        ));
        ui.horizontal(|ui| {
            ui.add(egui::TextEdit::singleline(&mut self.prefix).desired_width(f32::INFINITY));
            if ui.button(self.t("Localizar…", "参照…")).clicked() {
                self.choose_prefix();
            }
        });
        ui.add_space(8.0);
        ui.label(self.t(
            "Pacote de tema (.zip) exportado pelo NiceStudio:",
            "NiceStudioからエクスポートしたテーマパッケージ（.zip）：",
        ));
        ui.horizontal(|ui| {
            ui.add(egui::TextEdit::singleline(&mut self.package).desired_width(f32::INFINITY));
            if ui.button(self.t("Selecionar…", "選択…")).clicked() {
                self.choose_package();
            }
        });
        ui.add_space(12.0);
        ui.horizontal(|ui| {
            let apply = ui.add_enabled(
                !self.busy,
                egui::Button::new(self.t(
                    "Aplicar tema e cores dos scripts",
                    "テーマとスクリプトの色を適用",
                )),
            );
            if apply.clicked() {
                match self.with_prefix() {
                    Ok(prefix) => {
                        let package = PathBuf::from(self.package.trim());
                        self.start_task(context, move || core::apply_package(&package, &prefix));
                    }
                    Err(problem) => self.set_status(problem, true),
                }
            }
            let restore = ui.add_enabled(
                !self.busy,
                egui::Button::new(self.t("Restaurar backup", "バックアップを復元")),
            );
            if restore.clicked() {
                match self.with_prefix() {
                    Ok(prefix) => self.start_task(context, move || core::restore(&prefix)),
                    Err(problem) => self.set_status(problem, true),
                }
            }
        });
        ui.add_space(12.0);
        ui.label(self.t(
            "Feche o Roblox Studio antes de aplicar ou restaurar. O NiceStudio verifica os marcadores e hashes da versão do executável e mantém cópias para restauração.",
            "適用または復元する前にRoblox Studioを終了してください。NiceStudioは実行ファイルのマーカーとハッシュを検証し、復元用バックアップを保持します。",
        ));
    }

    fn render_launch_cpu(&mut self, ui: &mut egui::Ui, context: &egui::Context) {
        ui.heading(self.t("Iniciar Studio e CPU", "Studioの起動とCPU"));
        ui.label(self.t(
            "Comando personalizado do Vinegar (opcional — vazio usa detecção automática):",
            "Vinegarのカスタムコマンド（任意 — 空欄なら自動検出）：",
        ));
        ui.add(egui::TextEdit::singleline(&mut self.vinegar_command).desired_width(f32::INFINITY));
        ui.horizontal(|ui| {
            if ui.button(self.t("Detectar", "検出")).clicked() {
                self.detected = core::describe_launchers();
            }
            if ui
                .button(self.t("Diagnosticar Linux", "Linux環境を診断"))
                .clicked()
            {
                let prefix = if self.prefix.trim().is_empty() {
                    None
                } else {
                    Some(PathBuf::from(self.prefix.trim()))
                };
                self.start_task(context, move || {
                    Ok(core::diagnostics_report(prefix.as_deref()))
                });
            }
        });
        egui::Frame::group(ui.style()).show(ui, |ui| {
            ui.label(&self.detected);
        });
        ui.add_space(10.0);
        let cpu_label = self.t(
            "Ativar automaticamente o limite de CPU ao iniciar o Studio (experimental)",
            "Studio起動時にCPU制限を自動で有効化（実験的）",
        );
        ui.checkbox(&mut self.cpu_enabled, cpu_label);
        ui.horizontal(|ui| {
            ui.label(self.t("Limite:", "制限:"));
            ui.add(egui::TextEdit::singleline(&mut self.cpu_limit).desired_width(72.0));
            ui.label(self.t(
                "% da capacidade total (padrão 20%)",
                "%（マシン全体に対する割合、既定20%）",
            ));
        });
        ui.horizontal(|ui| {
            if ui
                .button(self.t("Ativar limite de CPU", "CPU制限を有効化"))
                .clicked()
            {
                self.start_cpu();
            }
            if ui
                .button(self.t("Parar limite de CPU", "CPU制限を停止"))
                .clicked()
            {
                self.stop_cpu();
            }
        });
        ui.label(&self.cpu_status);
        ui.add_space(12.0);
        let launch = ui.add_enabled(
            !self.busy,
            egui::Button::new(self.t(
                "Abrir Roblox Studio pelo Vinegar",
                "VinegarからRoblox Studioを起動",
            ))
            .min_size(egui::vec2(280.0, 38.0)),
        );
        if launch.clicked() {
            let command = self.vinegar_command.trim().to_string();
            if self.cpu_enabled {
                self.start_cpu();
            }
            self.start_task(context, move || {
                core::launch_studio(if command.is_empty() {
                    None
                } else {
                    Some(&command)
                })
            });
        }
        ui.add_space(8.0);
        ui.label(self.t(
            "O limitador é experimental: pausa brevemente o Studio com SIGSTOP/SIGCONT e pode causar pequenas interrupções. Fica desativado por padrão; mantenha o NiceStudio aberto enquanto estiver ativo.",
            "CPU制限は実験的機能です。SIGSTOP/SIGCONTでStudioを短時間停止するため、一時的な引っかかりが発生する場合があります。既定では無効です。有効中はNiceStudioを終了しないでください。",
        ));
    }

    fn render_fonts(&mut self, ui: &mut egui::Ui, context: &egui::Context) {
        ui.heading(self.t("Fontes", "フォント"));
        ui.label(self.t(
            "Arquivo de fonte individual (.ttf ou .otf):",
            "個別のフォントファイル（.ttf または .otf）：",
        ));
        ui.horizontal(|ui| {
            ui.add(egui::TextEdit::singleline(&mut self.font_path).desired_width(f32::INFINITY));
            if ui.button(self.t("Escolher…", "選択…")).clicked() {
                self.choose_font();
            }
        });
        ui.label(self.t(
            "Família da fonte (detectada automaticamente):",
            "フォントファミリー（自動検出）：",
        ));
        ui.add(egui::TextEdit::singleline(&mut self.font_family).desired_width(f32::INFINITY));
        ui.add_space(10.0);
        ui.horizontal(|ui| {
            let apply = ui.add_enabled(
                !self.busy,
                egui::Button::new(self.t("Aplicar fonte ao Studio", "Studioにフォントを適用")),
            );
            if apply.clicked() {
                match self.with_prefix() {
                    Ok(prefix) => {
                        let font = PathBuf::from(self.font_path.trim());
                        let family = self.font_family.trim().to_string();
                        self.start_task(context, move || {
                            core::apply_font(
                                &prefix,
                                &font,
                                if family.is_empty() {
                                    None
                                } else {
                                    Some(&family)
                                },
                            )
                        });
                    }
                    Err(problem) => self.set_status(problem, true),
                }
            }
            let restore = ui.add_enabled(
                !self.busy,
                egui::Button::new(self.t("Restaurar fontes originais", "元のフォントを復元")),
            );
            if restore.clicked() {
                match self.with_prefix() {
                    Ok(prefix) => self.start_task(context, move || core::restore_fonts(&prefix)),
                    Err(problem) => self.set_status(problem, true),
                }
            }
        });
        ui.add_space(8.0);
        ui.label(&self.font_status);
        ui.label(self.t(
            "Os arquivos BuilderSans, BuilderMono, BuilderExtended e FiraMono são copiados antes da substituição. Feche o Studio antes de aplicar ou restaurar.",
            "置換前にBuilderSans、BuilderMono、BuilderExtended、FiraMonoをバックアップします。適用または復元の前にStudioを終了してください。",
        ));
    }

    fn update_status(&mut self, context: &egui::Context) {
        self.poll_task();
        self.poll_cpu();
        if self.busy
            || self
                .cpu_thread
                .as_ref()
                .is_some_and(|worker| !worker.is_finished())
        {
            context.request_repaint_after(Duration::from_millis(120));
        }
    }
}

impl eframe::App for NiceStudioApp {
    fn update(&mut self, context: &egui::Context, _frame: &mut eframe::Frame) {
        self.update_status(context);

        egui::TopBottomPanel::top("header")
            .resizable(false)
            .frame(
                egui::Frame::new()
                    .fill(egui::Color32::from_rgb(14, 16, 22))
                    .inner_margin(egui::Margin::symmetric(18, 12)),
            )
            .show(context, |ui| self.render_header(ui));

        egui::TopBottomPanel::bottom("status")
            .resizable(false)
            .frame(
                egui::Frame::new()
                    .fill(egui::Color32::from_rgb(25, 30, 42))
                    .stroke(egui::Stroke::new(
                        1.0_f32,
                        egui::Color32::from_rgb(42, 49, 69),
                    ))
                    .inner_margin(egui::Margin::symmetric(16, 7)),
            )
            .show(context, |ui| {
                ui.horizontal(|ui| {
                    if self.busy {
                        ui.spinner();
                    } else if self.error_status {
                        ui.label(
                            egui::RichText::new("●").color(egui::Color32::from_rgb(248, 113, 113)),
                        );
                    } else {
                        ui.label(
                            egui::RichText::new("●").color(egui::Color32::from_rgb(52, 211, 153)),
                        );
                    }
                    let color = if self.error_status {
                        egui::Color32::from_rgb(248, 113, 113)
                    } else {
                        egui::Color32::from_rgb(142, 151, 173)
                    };
                    ui.label(egui::RichText::new(&self.status).size(11.0).color(color));
                });
            });

        egui::CentralPanel::default()
            .frame(
                egui::Frame::new()
                    .fill(egui::Color32::from_rgb(14, 16, 22))
                    .inner_margin(egui::Margin::same(16)),
            )
            .show(context, |ui| {
                self.render_tabs(ui);
                ui.add_space(11.0);
                egui::ScrollArea::vertical()
                    .auto_shrink([false, false])
                    .show(ui, |ui| match self.active_tab {
                        0 => self.render_welcome(ui),
                        1 => {
                            Self::panel_frame().show(ui, |ui| self.render_theme(ui, context));
                        }
                        2 => {
                            Self::panel_frame().show(ui, |ui| self.render_launch_cpu(ui, context));
                        }
                        _ => {
                            Self::panel_frame().show(ui, |ui| self.render_fonts(ui, context));
                        }
                    });
            });

        if context.input(|input| input.viewport().close_requested()) {
            self.persist();
            if let Some(stop) = &self.cpu_stop {
                stop.store(true, Ordering::Relaxed);
            }
        }
    }
}

impl Drop for NiceStudioApp {
    fn drop(&mut self) {
        if let Some(stop) = &self.cpu_stop {
            stop.store(true, Ordering::Relaxed);
        }
        if let Some(worker) = self.cpu_thread.take() {
            let _ = worker.join();
        }
    }
}

pub fn run() -> Result<(), eframe::Error> {
    let mut options = eframe::NativeOptions::default();
    options.viewport = egui::ViewportBuilder::default()
        .with_inner_size([1260.0, 820.0])
        .with_min_inner_size([820.0, 640.0]);
    options.renderer = eframe::Renderer::Glow;
    eframe::run_native(
        "NiceStudio",
        options,
        Box::new(|creation_context| {
            NiceStudioApp::install_nicestudio_style(&creation_context.egui_ctx);
            install_japanese_font_fallback(&creation_context.egui_ctx);
            Ok(Box::new(NiceStudioApp::new()))
        }),
    )
}

#[cfg(target_os = "linux")]
fn install_japanese_font_fallback(context: &egui::Context) {
    let mut candidates = Vec::<PathBuf>::new();
    // Ask Fontconfig for the best Japanese-capable font instead of assuming
    // one fixed distro-specific installation path.
    if let Ok(output) = std::process::Command::new("fc-match")
        .args(["-f", "%{file}", "sans:lang=ja"])
        .output()
    {
        if output.status.success() {
            let matched = String::from_utf8_lossy(&output.stdout).trim().to_string();
            if !matched.is_empty() {
                candidates.push(PathBuf::from(matched));
            }
        }
    }
    if let Some(home) = std::env::var_os("HOME").map(PathBuf::from) {
        candidates.extend([
            home.join(".local/share/fonts/NotoSansJP-Regular.ttf"),
            home.join(".local/share/fonts/NotoSansJP-Regular.otf"),
            home.join(".fonts/NotoSansJP-Regular.ttf"),
            home.join(".fonts/NotoSansJP-Regular.otf"),
            home.join(".local/share/fonts/ipag.ttf"),
        ]);
    }
    candidates.extend([
        PathBuf::from("/usr/share/fonts/opentype/noto/NotoSansCJKjp-Regular.otf"),
        PathBuf::from("/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.otf"),
        PathBuf::from("/usr/share/fonts/truetype/noto/NotoSansJP-Regular.ttf"),
        PathBuf::from("/usr/share/fonts/opentype/ipaexfont-gothic/ipaexg.ttf"),
        PathBuf::from("/usr/share/fonts/opentype/ipafont-gothic/ipag.ttf"),
        PathBuf::from("/usr/share/fonts/truetype/takao-gothic/TakaoGothic.ttf"),
        PathBuf::from("/usr/share/fonts/truetype/vlgothic/VL-Gothic-Regular.ttf"),
    ]);

    for path in candidates {
        let extension = path
            .extension()
            .and_then(|value| value.to_str())
            .unwrap_or("");
        if !matches!(extension.to_ascii_lowercase().as_str(), "ttf" | "otf") {
            continue;
        }
        let Ok(bytes) = fs::read(&path) else {
            continue;
        };
        if bytes.len() < 1024 {
            continue;
        }

        let mut fonts = egui::FontDefinitions::default();
        let font_name = "nicestudio-japanese-fallback".to_string();
        fonts.font_data.insert(
            font_name.clone(),
            Arc::new(egui::FontData::from_owned(bytes)),
        );
        fonts
            .families
            .entry(egui::FontFamily::Proportional)
            .or_default()
            .push(font_name.clone());
        fonts
            .families
            .entry(egui::FontFamily::Monospace)
            .or_default()
            .push(font_name);
        context.set_fonts(fonts);
        return;
    }

    eprintln!(
        "NiceStudio: no Japanese font found. Install Noto CJK or IPA Gothic fonts to display 日本語 correctly."
    );
}

#[cfg(not(target_os = "linux"))]
fn install_japanese_font_fallback(_context: &egui::Context) {}
