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

    fn render_header(&mut self, ui: &mut egui::Ui) {
        ui.horizontal(|ui| {
            ui.heading("NiceStudio");
            ui.add_space(8.0);
            ui.label(self.t(
                "Companheiro nativo em Rust para Linux / Vinegar",
                "Linux / Vinegar向けRustネイティブコンパニオン",
            ));
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                egui::ComboBox::from_id_salt("language")
                    .selected_text(if self.language == Language::Japanese {
                        "日本語"
                    } else {
                        "Português"
                    })
                    .show_ui(ui, |ui| {
                        ui.selectable_value(&mut self.language, Language::Portuguese, "Português");
                        ui.selectable_value(&mut self.language, Language::Japanese, "日本語");
                    });
            });
        });
        ui.label(self.t(
            "Aplica temas e cores do editor, gerencia fontes, inicia o Studio e monitora a CPU.",
            "テーマとスクリプトエディターの色、フォント、Studioの起動、CPU制限を管理します。",
        ));
        ui.separator();
    }

    fn render_tabs(&mut self, ui: &mut egui::Ui) {
        ui.horizontal(|ui| {
            for (index, label) in [
                self.t("Tema e cores dos scripts", "テーマとスクリプトの色"),
                self.t("Iniciar Studio e CPU", "Studioの起動とCPU"),
                self.t("Fontes", "フォント"),
            ]
            .into_iter()
            .enumerate()
            {
                if ui
                    .selectable_label(self.active_tab == index, label)
                    .clicked()
                {
                    self.active_tab = index;
                }
            }
        });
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
        egui::TopBottomPanel::top("header").show(context, |ui| self.render_header(ui));
        egui::TopBottomPanel::bottom("status").show(context, |ui| {
            ui.separator();
            if self.busy {
                ui.horizontal(|ui| {
                    ui.spinner();
                    ui.label(&self.status);
                });
            } else if self.error_status {
                ui.colored_label(egui::Color32::LIGHT_RED, &self.status);
            } else {
                ui.label(&self.status);
            }
        });
        egui::CentralPanel::default().show(context, |ui| {
            self.render_tabs(ui);
            egui::ScrollArea::vertical()
                .auto_shrink([false, false])
                .show(ui, |ui| match self.active_tab {
                    0 => self.render_theme(ui, context),
                    1 => self.render_launch_cpu(ui, context),
                    _ => self.render_fonts(ui, context),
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
        .with_inner_size([860.0, 700.0])
        .with_min_inner_size([680.0, 560.0]);
    options.renderer = eframe::Renderer::Glow;
    eframe::run_native(
        "NiceStudio",
        options,
        Box::new(|creation_context| {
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
