use std::env;
use std::ffi::{OsStr, OsString};
use std::fs;
use std::path::PathBuf;
use std::process::{Command, ExitCode, Stdio};

#[cfg(unix)]
use std::os::unix::fs::PermissionsExt;

const EMBEDDED_SCRIPT: &str = include_str!("../../nicestudio_vinegar.py");

fn command_exists(name: &str) -> bool {
    Command::new("sh")
        .args([
            "-c",
            "command -v \"$1\" >/dev/null 2>&1",
            "nicestudio",
            name,
        ])
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .status()
        .map(|status| status.success())
        .unwrap_or(false)
}

fn tkinter_available(python: &str) -> bool {
    Command::new(python)
        .args(["-c", "import tkinter; import _tkinter"])
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .status()
        .map(|status| status.success())
        .unwrap_or(false)
}

fn is_root() -> bool {
    fs::read_to_string("/proc/self/status")
        .ok()
        .and_then(|contents| {
            contents
                .lines()
                .find(|line| line.starts_with("Uid:"))
                .and_then(|line| line.split_whitespace().nth(1))
                .map(|uid| uid == "0")
        })
        .unwrap_or(false)
}

fn tkinter_install_plan_for(manager: &str) -> Option<(&'static str, &'static str)> {
    match manager {
        "apt-get" => Some((
            "apt-get update && apt-get install -y python3-tk",
            "sudo apt-get update && sudo apt-get install -y python3-tk",
        )),
        "dnf" => Some((
            "dnf install -y python3-tkinter",
            "sudo dnf install -y python3-tkinter",
        )),
        "pacman" => Some((
            "pacman -S --needed --noconfirm tk",
            "sudo pacman -S --needed tk",
        )),
        "zypper" => Some((
            "zypper --non-interactive install python3-tk",
            "sudo zypper install python3-tk",
        )),
        // Alpine's current package is python3-tkinter (not py3-tkinter).
        "apk" => Some((
            "apk add python3-tkinter tcl tk",
            "sudo apk add python3-tkinter tcl tk",
        )),
        _ => None,
    }
}

fn tkinter_install_plan() -> Option<(&'static str, &'static str)> {
    for manager in ["apt-get", "dnf", "pacman", "zypper", "apk"] {
        if command_exists(manager) {
            return tkinter_install_plan_for(manager);
        }
    }
    None
}

fn ensure_tkinter(python: &str) -> Result<(), String> {
    if tkinter_available(python) {
        return Ok(());
    }

    eprintln!(
        "NiceStudio: Tkinter não foi encontrado. Vou tentar instalar o componente gráfico necessário."
    );

    let (install_command, manual_command) = tkinter_install_plan().ok_or_else(|| {
        "Tkinter não está disponível e não reconheci um gerenciador de pacotes compatível.\n         Instale o pacote Tkinter da sua distribuição e execute NiceStudio novamente."
            .to_string()
    })?;

    let mut installer = if is_root() {
        let mut command = Command::new("sh");
        command.args(["-c", install_command]);
        command
    } else if command_exists("pkexec") {
        let mut command = Command::new("pkexec");
        command.args(["sh", "-c", install_command]);
        command
    } else if command_exists("sudo") {
        let mut command = Command::new("sudo");
        command.args(["sh", "-c", install_command]);
        command
    } else {
        return Err(format!(
            "Tkinter não está instalado e não encontrei pkexec/sudo para solicitar autorização.\n             Abra um terminal e execute:\n  {manual_command}\n             Depois, abra o NiceStudio novamente."
        ));
    };

    let status = installer.status().map_err(|error| {
        format!(
            "Não consegui iniciar a instalação automática do Tkinter: {error}\n             Para instalar manualmente, execute:\n  {manual_command}"
        )
    })?;

    if !status.success() {
        return Err(format!(
            "A instalação automática do Tkinter não foi concluída (código: {}).\n             Autorize a instalação na janela do sistema ou execute manualmente:\n  {manual_command}",
            status
                .code()
                .map_or_else(|| "desconhecido".to_string(), |code| code.to_string())
        ));
    }

    if !tkinter_available(python) {
        return Err(
            "O gerenciador de pacotes concluiu a instalação, mas o Python selecionado ainda não consegue importar Tkinter.\n             Verifique se a variável PYTHON aponta para o Python do sistema e tente novamente."
                .to_string(),
        );
    }

    eprintln!("NiceStudio: Tkinter instalado e verificado. Abrindo a interface...");
    Ok(())
}

fn cache_script_path() -> Result<PathBuf, String> {
    let xdg_cache_home = env::var_os("XDG_CACHE_HOME");
    let home = env::var_os("HOME");
    let cache_root = cache_root_from(xdg_cache_home.as_deref(), home.as_deref())?;

    let app_dir = cache_root.join("nicestudio-vinegar").join("embedded");
    fs::create_dir_all(&app_dir)
        .map_err(|e| format!("Não foi possível criar o cache do NiceStudio: {e}"))?;

    #[cfg(unix)]
    fs::set_permissions(&app_dir, fs::Permissions::from_mode(0o700))
        .map_err(|e| format!("Não foi possível proteger a pasta de cache: {e}"))?;

    let script_path = app_dir.join("nicestudio_vinegar.py");
    let current = fs::read_to_string(&script_path).ok();
    if current.as_deref() != Some(EMBEDDED_SCRIPT) {
        let temporary = app_dir.join("nicestudio_vinegar.py.tmp");
        fs::write(&temporary, EMBEDDED_SCRIPT)
            .map_err(|e| format!("Não foi possível extrair o módulo Linux incorporado: {e}"))?;

        #[cfg(unix)]
        fs::set_permissions(&temporary, fs::Permissions::from_mode(0o600))
            .map_err(|e| format!("Não foi possível proteger o módulo extraído: {e}"))?;

        fs::rename(&temporary, &script_path)
            .map_err(|e| format!("Não foi possível atualizar o módulo incorporado: {e}"))?;
    }

    Ok(script_path)
}

fn python_command_from(value: Option<String>) -> String {
    value
        .map(|candidate| candidate.trim().to_string())
        .filter(|candidate| !candidate.is_empty())
        .unwrap_or_else(|| "python3".to_string())
}

fn python_command() -> String {
    python_command_from(env::var("PYTHON").ok())
}

fn is_help_request(arguments: &[OsString]) -> bool {
    arguments
        .iter()
        .any(|arg| arg == OsStr::new("--help") || arg == OsStr::new("-h"))
}

fn requests_gui(arguments: &[OsString]) -> bool {
    let exits_before_gui = arguments
        .iter()
        .any(|arg| arg == OsStr::new("--detect-vinegar") || arg == OsStr::new("--cpu-cap"));
    !exits_before_gui
        && (arguments.is_empty() || arguments.iter().any(|arg| arg == OsStr::new("--gui")))
}

fn display_available_from(value: Option<&OsStr>) -> bool {
    value
        .map(|display| !display.to_string_lossy().trim().is_empty())
        .unwrap_or(false)
}

fn cache_root_from(
    xdg_cache_home: Option<&OsStr>,
    home: Option<&OsStr>,
) -> Result<PathBuf, String> {
    if let Some(configured) = xdg_cache_home.map(PathBuf::from) {
        if !configured.as_os_str().is_empty() && configured.is_absolute() {
            return Ok(configured);
        }
    }

    let home_path = home
        .map(PathBuf::from)
        .filter(|path| !path.as_os_str().is_empty() && path.is_absolute())
        .ok_or_else(|| {
            "Não foi possível localizar uma pasta pessoal absoluta para o cache do NiceStudio."
                .to_string()
        })?;
    Ok(home_path.join(".cache"))
}

fn run() -> Result<i32, String> {
    let python = python_command();
    let arguments: Vec<_> = env::args_os().skip(1).collect();
    let shows_help = is_help_request(&arguments);
    let opens_gui = requests_gui(&arguments);

    // Tkinter on Linux uses the X11 display API. Wayland desktops normally
    // provide DISPLAY through XWayland; fail clearly instead of a Tcl traceback.
    if opens_gui && !shows_help && !display_available_from(env::var_os("DISPLAY").as_deref()) {
        return Err(
            "A interface gráfica precisa de uma sessão X11 ou XWayland ativa (variável DISPLAY). \
             Em sessões Wayland, habilite o XWayland; em conexões SSH, use encaminhamento X11. \
             Os comandos de terminal --help e --detect-vinegar continuam disponíveis."
                .to_string(),
        );
    }

    let probe = Command::new(&python)
        .args(["-c", "import sys; print(sys.version.split()[0])"])
        .output()
        .map_err(|e| {
            format!(
                "O NiceStudio precisa do Python 3 para executar o módulo Linux.\n                 Não consegui iniciar '{python}': {e}\n                 Instale Python 3 ou ajuste a variável PYTHON."
            )
        })?;

    if !probe.status.success() {
        let detail = String::from_utf8_lossy(&probe.stderr).trim().to_string();
        return Err(format!(
            "'{python}' não conseguiu iniciar o Python 3. {}",
            if detail.is_empty() {
                String::new()
            } else {
                format!("Detalhe: {detail}")
            }
        ));
    }

    // CLI commands do not need Tkinter. Only prepare the GUI dependency when a window is requested.
    if opens_gui && !shows_help {
        ensure_tkinter(&python)?;
    }

    let script = cache_script_path()?;
    let status = Command::new(&python)
        .arg(&script)
        .args(arguments)
        .status()
        .map_err(|e| format!("Não foi possível iniciar o NiceStudio Linux: {e}"))?;

    Ok(status.code().unwrap_or(1))
}

fn main() -> ExitCode {
    match run() {
        Ok(code) => ExitCode::from(code.clamp(0, 255) as u8),
        Err(message) => {
            eprintln!("NiceStudio: {message}");
            ExitCode::from(1)
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn args(values: &[&str]) -> Vec<OsString> {
        values.iter().map(|value| OsString::from(*value)).collect()
    }

    #[test]
    fn tkinter_package_names_match_supported_linux_distributions() {
        let cases = [
            ("apt-get", "python3-tk", "python3-tk"),
            ("dnf", "python3-tkinter", "python3-tkinter"),
            ("pacman", "tk", "tk"),
            ("zypper", "python3-tk", "python3-tk"),
            ("apk", "python3-tkinter", "python3-tkinter"),
        ];
        for (manager, package, manual_package) in cases {
            let (install, manual) = tkinter_install_plan_for(manager)
                .unwrap_or_else(|| panic!("missing plan for {manager}"));
            assert!(
                install.contains(package),
                "{manager} install command should include {package}"
            );
            assert!(
                manual.contains(manual_package),
                "{manager} manual command should include {manual_package}"
            );
        }
        assert!(tkinter_install_plan_for("unknown").is_none());
    }
    #[test]
    fn gui_opens_without_arguments_and_with_gui_flag() {
        assert!(requests_gui(&[]));
        assert!(requests_gui(&args(&["--gui"])));
    }

    #[test]
    fn diagnostic_and_maintenance_commands_do_not_request_gui() {
        assert!(!requests_gui(&args(&["--detect-vinegar"])));
        assert!(!requests_gui(&args(&["--cpu-cap"])));
        assert!(!requests_gui(&args(&["--apply", "--package", "theme.zip"])));
        assert!(!requests_gui(&args(&["--restore"])));
    }

    #[test]
    fn empty_python_override_falls_back_to_system_python() {
        assert_eq!(python_command_from(None), "python3");
        assert_eq!(python_command_from(Some(String::new())), "python3");
        assert_eq!(python_command_from(Some("   ".to_string())), "python3");
        assert_eq!(
            python_command_from(Some("python3.12".to_string())),
            "python3.12"
        );
        assert_eq!(
            python_command_from(Some("  python3.12  ".to_string())),
            "python3.12"
        );
    }

    #[test]
    fn cache_root_uses_only_absolute_xdg_overrides() {
        let home = env::temp_dir().join("nicestudio-home-test");
        let configured = env::temp_dir().join("nicestudio-xdg-cache-test");
        assert_eq!(
            cache_root_from(Some(configured.as_os_str()), Some(home.as_os_str())).unwrap(),
            configured
        );
        assert_eq!(
            cache_root_from(Some(OsStr::new("")), Some(home.as_os_str())).unwrap(),
            home.join(".cache")
        );
        assert_eq!(
            cache_root_from(Some(OsStr::new("relative-cache")), Some(home.as_os_str())).unwrap(),
            home.join(".cache")
        );
        assert!(cache_root_from(Some(OsStr::new("relative-cache")), None).is_err());
    }

    #[test]
    fn graphical_mode_requires_a_nonempty_x11_display() {
        assert!(display_available_from(Some(OsStr::new(":0"))));
        assert!(display_available_from(Some(OsStr::new("unix:1"))));
        assert!(!display_available_from(None));
        assert!(!display_available_from(Some(OsStr::new(""))));
        assert!(!display_available_from(Some(OsStr::new("   "))));
    }
    #[test]
    fn help_never_requires_a_gui() {
        assert!(is_help_request(&args(&["--help"])));
        assert!(is_help_request(&args(&["-h"])));
        assert!(!requests_gui(&args(&["--help"])));
    }
}
