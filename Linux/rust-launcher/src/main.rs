mod core;
mod gui;

use core::{AppResult, CPU_LIMIT_DEFAULT, CpuReport, NiceStudioError};
use serde_json::Value;
use std::env;
use std::path::PathBuf;
use std::process::ExitCode;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::mpsc;
use std::thread;
use std::time::Duration;

const HELP: &str = r#"NiceStudio — personalizador nativo para Linux / Vinegar

USO
  NiceStudio [--gui]
  NiceStudio --detect-vinegar
  NiceStudio --diagnostics [--prefix pasta]
  NiceStudio --apply --package arquivo.zip [--prefix pasta]
  NiceStudio --restore [--prefix pasta]
  NiceStudio --launch [--vinegar-command "comando"]
  NiceStudio --font arquivo.ttf [--font-family "Família"] [--prefix pasta]
  NiceStudio --restore-fonts [--prefix pasta]
  NiceStudio --cpu-cap [--cpu-limit 20] [--prefix pasta]

OPÇÕES
  --gui                  Abre a interface gráfica Rust.
  --prefix PASTA         Prefixo Wine/Vinegar (detectado automaticamente).
  --package ARQUIVO      Pacote ZIP exportado pelo NiceStudio.
  --apply                Aplica os temas e cores do pacote.
  --restore              Restaura os temas e o executável original.
  --launch               Inicia o Roblox Studio pelo Vinegar.
  --detect-vinegar       Exibe os comandos e prefixos detectados.
  --diagnostics          Gera um relatório somente leitura do ambiente Linux.
  --vinegar-command CMD  Define um comando personalizado do Vinegar.
  --font ARQUIVO         Aplica uma fonte TTF/OTF individual.
  --font-family NOME     Sobrescreve o nome da família da fonte.
  --restore-fonts        Restaura os arquivos de fonte originais.
  --cpu-cap              Ativa o limite de CPU até Ctrl+C.
  --cpu-limit VALOR      Limite em % da capacidade total (padrão: 20).
  --help                 Exibe esta ajuda.
  --version              Exibe a versão.

REQUISITOS
  Linux x86_64, Roblox Studio instalado pelo Vinegar e ambiente gráfico X11
  ou Wayland. O programa não depende de Python nem de Tkinter.
"#;

#[derive(Default)]
struct Args {
    gui: bool,
    detect: bool,
    diagnostics: bool,
    apply: bool,
    restore: bool,
    launch: bool,
    cpu_cap: bool,
    restore_fonts: bool,
    prefix: Option<PathBuf>,
    package: Option<PathBuf>,
    font: Option<PathBuf>,
    font_family: Option<String>,
    vinegar_command: Option<String>,
    cpu_limit: Option<f64>,
}

fn take_value(args: &[String], index: &mut usize, option: &str) -> Result<String, String> {
    *index += 1;
    args.get(*index)
        .cloned()
        .ok_or_else(|| format!("A opção {option} precisa de um valor."))
}

fn parse_args() -> Result<Args, String> {
    let values: Vec<String> = env::args().skip(1).collect();
    let mut parsed = Args::default();
    let mut index = 0;
    while index < values.len() {
        match values[index].as_str() {
            "--gui" => parsed.gui = true,
            "--detect-vinegar" => parsed.detect = true,
            "--diagnostics" | "--diagnose" => parsed.diagnostics = true,
            "--apply" => parsed.apply = true,
            "--restore" => parsed.restore = true,
            "--launch" => parsed.launch = true,
            "--cpu-cap" => parsed.cpu_cap = true,
            "--restore-fonts" => parsed.restore_fonts = true,
            "--prefix" => {
                parsed.prefix = Some(PathBuf::from(take_value(&values, &mut index, "--prefix")?))
            }
            "--package" => {
                parsed.package = Some(PathBuf::from(take_value(&values, &mut index, "--package")?))
            }
            "--font" => {
                parsed.font = Some(PathBuf::from(take_value(&values, &mut index, "--font")?))
            }
            "--font-family" => {
                parsed.font_family = Some(take_value(&values, &mut index, "--font-family")?)
            }
            "--vinegar-command" => {
                parsed.vinegar_command = Some(take_value(&values, &mut index, "--vinegar-command")?)
            }
            "--cpu-limit" => {
                let value = take_value(&values, &mut index, "--cpu-limit")?;
                let parsed_value = value
                    .replace(',', ".")
                    .parse::<f64>()
                    .map_err(|_| format!("Valor inválido para --cpu-limit: {value}"))?;
                if !parsed_value.is_finite() {
                    return Err("O limite de CPU precisa ser um número finito.".into());
                }
                parsed.cpu_limit = Some(parsed_value.clamp(1.0, 100.0));
            }
            "--help" | "-h" => {
                print!("{HELP}");
                std::process::exit(0);
            }
            "--version" | "-V" => {
                println!("NiceStudio {}", env!("CARGO_PKG_VERSION"));
                std::process::exit(0);
            }
            unknown => {
                return Err(format!(
                    "Opção desconhecida: {unknown}\nUse --help para ver os comandos."
                ));
            }
        }
        index += 1;
    }
    Ok(parsed)
}

fn update_config(key: &str, value: Value) -> AppResult<()> {
    let mut config = core::load_config();
    config.insert(key.to_string(), value);
    core::save_config(&config)
}

fn chosen_prefix(explicit: Option<PathBuf>) -> AppResult<PathBuf> {
    explicit.or_else(core::detect_prefix).ok_or_else(|| {
        NiceStudioError(
            "Prefixo Vinegar não encontrado. Use --prefix /caminho/para/prefixes/studio.".into(),
        )
    })
}

fn run_cpu_limit(limit: f64) -> AppResult<()> {
    let stop = Arc::new(AtomicBool::new(false));
    let signal_stop = Arc::clone(&stop);
    ctrlc::set_handler(move || signal_stop.store(true, Ordering::Relaxed))
        .map_err(|e| NiceStudioError(format!("Não foi possível registrar Ctrl+C: {e}")))?;
    let (tx, rx) = mpsc::channel::<CpuReport>();
    println!(
        "Limitando o Roblox Studio a {limit:.1}% da capacidade total. Pressione Ctrl+C para parar."
    );
    let worker_stop = Arc::clone(&stop);
    let worker = thread::spawn(move || core::cpu_cap_loop(limit, worker_stop, Some(tx)));
    while !stop.load(Ordering::Relaxed) {
        match rx.recv_timeout(Duration::from_millis(250)) {
            Ok(report) => println!(
                "Roblox Studio: {} processo(s) · CPU {:.1}% · pausa {} ms",
                report.process_count, report.usage_percent, report.stopped_millis
            ),
            Err(mpsc::RecvTimeoutError::Timeout) => {}
            Err(mpsc::RecvTimeoutError::Disconnected) => break,
        }
    }
    stop.store(true, Ordering::Relaxed);
    match worker.join() {
        Ok(result) => result,
        Err(_) => Err(NiceStudioError(
            "O monitor de CPU foi encerrado inesperadamente.".into(),
        )),
    }
}

fn run_cli(args: Args) -> AppResult<i32> {
    if let Some(command) = args.vinegar_command.as_deref() {
        update_config("VinegarCommand", Value::String(command.to_string()))?;
    }
    if args.detect {
        println!("{}", core::describe_launchers());
        return Ok(0);
    }
    if args.diagnostics {
        println!("{}", core::diagnostics_report(args.prefix.as_deref()));
        return Ok(0);
    }
    if args.cpu_cap {
        let configured = core::load_config()
            .get("CpuLimitPercent")
            .and_then(Value::as_f64)
            .unwrap_or(CPU_LIMIT_DEFAULT);
        let limit = args.cpu_limit.unwrap_or(configured);
        update_config("CpuLimitPercent", Value::from(limit))?;
        run_cpu_limit(limit)?;
        return Ok(0);
    }

    let has_command =
        args.apply || args.restore || args.launch || args.font.is_some() || args.restore_fonts;
    if args.gui || !has_command {
        gui::run().map_err(|e| {
            NiceStudioError(format!("Não foi possível abrir a interface gráfica: {e}"))
        })?;
        return Ok(0);
    }

    let prefix = chosen_prefix(args.prefix)?;
    if args.apply {
        let package = args.package.as_deref().ok_or_else(|| {
            NiceStudioError("Use --package caminho/do/pacote.zip junto com --apply.".into())
        })?;
        println!("{}", core::apply_package(package, &prefix)?);
    }
    if args.restore {
        println!("{}", core::restore(&prefix)?);
    }
    if let Some(font) = args.font {
        println!(
            "{}",
            core::apply_font(&prefix, &font, args.font_family.as_deref())?
        );
    }
    if args.restore_fonts {
        println!("{}", core::restore_fonts(&prefix)?);
    }
    if args.launch {
        println!("{}", core::launch_studio(args.vinegar_command.as_deref())?);
    }
    Ok(0)
}

fn main() -> ExitCode {
    match parse_args().and_then(|args| run_cli(args).map_err(|e| e.to_string())) {
        Ok(code) => ExitCode::from(code.clamp(0, 255) as u8),
        Err(message) => {
            eprintln!("NiceStudio: {message}");
            ExitCode::from(1)
        }
    }
}
