use chrono::Utc;
use fs2::FileExt;
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value};
use sha2::{Digest, Sha256};
use std::collections::{BTreeMap, HashMap, HashSet};
use std::env;
use std::fs::{self, File, OpenOptions};
use std::io::{Read, Seek, SeekFrom, Write};
use std::path::{Component, Path, PathBuf};
use std::process::{Command, Stdio};
use std::sync::atomic::AtomicBool;
#[cfg(target_os = "linux")]
use std::sync::atomic::Ordering;
use std::sync::{Arc, mpsc::Sender};
use std::thread;
use std::time::Duration;
#[cfg(target_os = "linux")]
use std::time::Instant;
use zip::ZipArchive;

pub const APP_ID: &str = "org.vinegarhq.Vinegar";
pub const ORIGINAL_MARKER: &[u8; 10] = b":/Platform";
pub const PATCHED_MARKER: &[u8; 10] = b"C:/Platfor";
pub const THEME_FILES: [&str; 2] = ["FoundationDarkTheme.json", "FoundationLightTheme.json"];
pub const PACKAGE_FORMAT: &str = "NiceStudioVinegarPackage/1";
pub const CPU_LIMIT_DEFAULT: f64 = 20.0;
const MAX_THEME_BYTES: u64 = 32 * 1024 * 1024;
const CHUNK_SIZE: usize = 8 * 1024 * 1024;

#[derive(Debug, Clone)]
pub struct NiceStudioError(pub String);

impl std::fmt::Display for NiceStudioError {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.0)
    }
}
impl std::error::Error for NiceStudioError {}
pub type AppResult<T> = Result<T, NiceStudioError>;

fn error(message: impl Into<String>) -> NiceStudioError {
    NiceStudioError(message.into())
}

fn home_dir() -> PathBuf {
    env::var_os("HOME")
        .map(PathBuf::from)
        .filter(|path| path.is_absolute())
        .unwrap_or_else(|| env::current_dir().unwrap_or_else(|_| PathBuf::from(".")))
}

fn xdg_dir(variable: &str, fallback: PathBuf) -> PathBuf {
    env::var_os(variable)
        .map(PathBuf::from)
        .filter(|path| path.is_absolute())
        .unwrap_or(fallback)
}

pub fn config_path() -> PathBuf {
    xdg_dir("XDG_CONFIG_HOME", home_dir().join(".config"))
        .join("nicestudio-vinegar")
        .join("config.json")
}

pub fn state_home() -> PathBuf {
    xdg_dir("XDG_STATE_HOME", home_dir().join(".local").join("state"))
}

pub fn load_config() -> Map<String, Value> {
    fs::read(config_path())
        .ok()
        .and_then(|bytes| serde_json::from_slice::<Value>(&bytes).ok())
        .and_then(|value| value.as_object().cloned())
        .unwrap_or_default()
}

pub fn save_config(config: &Map<String, Value>) -> AppResult<()> {
    let bytes = serde_json::to_vec_pretty(config)
        .map_err(|e| error(format!("Configuração inválida: {e}")))?;
    atomic_write(&config_path(), &bytes)
}

pub fn parse_limit(value: &str, default: f64) -> f64 {
    let parsed = value.trim().replace(',', ".").parse::<f64>().ok();
    let number = parsed
        .filter(|number| number.is_finite())
        .unwrap_or(default);
    number.clamp(1.0, 100.0)
}

fn home_config_value(name: &str) -> Option<String> {
    load_config()
        .get(name)
        .and_then(Value::as_str)
        .map(ToOwned::to_owned)
}

fn data_roots() -> Vec<PathBuf> {
    let home = home_dir();
    let mut candidates = vec![
        home.join(".var")
            .join("app")
            .join(APP_ID)
            .join("data")
            .join("vinegar"),
        xdg_dir("XDG_DATA_HOME", home.join(".local").join("share")).join("vinegar"),
        home.join(".local").join("share").join("vinegar"),
    ];
    let mut seen = HashSet::new();
    candidates.retain(|path| path.is_dir() && seen.insert(path.clone()));
    candidates
}

pub fn detect_prefix() -> Option<PathBuf> {
    data_roots().into_iter().find_map(|root| {
        let candidate = root.join("prefixes").join("studio");
        (candidate.join("drive_c").is_dir()).then(|| candidate.canonicalize().unwrap_or(candidate))
    })
}

fn which(name: &str) -> Option<PathBuf> {
    let candidate = Path::new(name);
    if candidate.components().count() > 1 {
        return candidate.is_file().then(|| candidate.to_path_buf());
    }
    env::var_os("PATH").and_then(|paths| {
        env::split_paths(&paths)
            .map(|folder| folder.join(name))
            .find(|path| path.is_file())
    })
}

fn which_all(names: &[&str]) -> Vec<PathBuf> {
    let mut found = Vec::new();
    for name in names {
        if let Some(path) = which(name) {
            if !found.contains(&path) {
                found.push(path);
            }
        }
    }
    for folder in [".local/bin", "bin", ".cargo/bin", "Applications"] {
        for name in names {
            let path = home_dir().join(folder).join(name);
            if path.is_file() && !found.contains(&path) {
                found.push(path);
            }
        }
    }
    found
}

pub fn flatpak_vinegar_available() -> Option<PathBuf> {
    let flatpak = which("flatpak")?;
    Command::new(&flatpak)
        .args(["info", APP_ID])
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .status()
        .ok()
        .filter(|status| status.success())
        .map(|_| flatpak)
}

pub fn parse_command(value: &str) -> AppResult<Vec<String>> {
    let parts = shell_words::split(value)
        .map_err(|e| error(format!("Comando do Vinegar inválido: {e}")))?;
    if parts.is_empty() {
        return Err(error(
            "Informe um comando do Vinegar, por exemplo: flatpak run org.vinegarhq.Vinegar.",
        ));
    }
    Ok(parts)
}

pub fn candidate_launch_commands(custom: Option<&str>) -> AppResult<Vec<Vec<String>>> {
    let mut commands = Vec::new();
    if let Some(value) = custom.map(str::trim).filter(|value| !value.is_empty()) {
        let base = parse_command(value)?;
        commands.push(base.clone());
        let has_studio = base
            .iter()
            .skip(1)
            .any(|part| part.eq_ignore_ascii_case("studio"));
        if !has_studio && base.len() <= 8 {
            let mut with_run = base.clone();
            with_run.extend(["studio".into(), "run".into()]);
            commands.push(with_run);
            let mut without_run = base;
            without_run.push("studio".into());
            commands.push(without_run);
        }
    } else {
        if let Some(flatpak) = flatpak_vinegar_available() {
            let binary = flatpak.to_string_lossy().into_owned();
            commands.push(vec![
                binary.clone(),
                "run".into(),
                APP_ID.into(),
                "studio".into(),
                "run".into(),
            ]);
            commands.push(vec![binary, "run".into(), APP_ID.into(), "studio".into()]);
        }
        for binary in which_all(&["vinegar", "vinegar-cli", "vinegar-bin"]) {
            let value = binary.to_string_lossy().into_owned();
            commands.push(vec![value.clone(), "studio".into(), "run".into()]);
            commands.push(vec![value, "studio".into()]);
        }
    }
    let mut unique = Vec::new();
    for command in commands {
        if !command.is_empty() && !unique.contains(&command) {
            unique.push(command);
        }
    }
    Ok(unique)
}

pub fn describe_launchers() -> String {
    let mut lines = Vec::new();
    if let Some(custom) = home_config_value("VinegarCommand") {
        lines.push(format!("Comando personalizado salvo: {custom}"));
    }
    if let Some(flatpak) = flatpak_vinegar_available() {
        lines.push(format!(
            "Flatpak encontrado: {} run {APP_ID}",
            flatpak.display()
        ));
    } else {
        lines.push(format!("Flatpak: {APP_ID} não encontrado ou não instalado"));
    }
    let binaries = which_all(&["vinegar", "vinegar-cli", "vinegar-bin"]);
    if binaries.is_empty() {
        lines.push("Comando 'vinegar' não encontrado no PATH".into());
    } else {
        lines.push(format!(
            "Comandos Vinegar encontrados: {}",
            binaries
                .iter()
                .map(|path| path.display().to_string())
                .collect::<Vec<_>>()
                .join(", ")
        ));
    }
    let roots = data_roots();
    lines.push(format!(
        "Pastas de dados do Vinegar: {}",
        if roots.is_empty() {
            "nenhuma encontrada".into()
        } else {
            roots
                .iter()
                .map(|path| path.display().to_string())
                .collect::<Vec<_>>()
                .join(", ")
        }
    ));
    lines.push(format!(
        "Prefixo Wine detectado: {}",
        detect_prefix().map_or_else(
            || "não encontrado".into(),
            |path| path.display().to_string()
        )
    ));
    lines.join("\n")
}

pub fn launch_studio(custom_command: Option<&str>) -> AppResult<String> {
    let saved_custom = home_config_value("VinegarCommand");
    let custom = custom_command
        .filter(|value| !value.trim().is_empty())
        .or(saved_custom.as_deref());
    let commands = candidate_launch_commands(custom)?;
    if commands.is_empty() {
        return Err(error(
            "Não encontrei o Vinegar (Flatpak org.vinegarhq.Vinegar nem o comando 'vinegar' no PATH). Instale o Vinegar ou informe um comando personalizado.",
        ));
    }
    let mut failures = Vec::new();
    for command in commands {
        let executable = &command[0];
        if which(executable).is_none() && !Path::new(executable).is_file() {
            failures.push(format!("{executable}: comando não encontrado no PATH"));
            continue;
        }
        #[cfg(unix)]
        let mut child_command = {
            use std::os::unix::process::CommandExt;
            let mut cmd = Command::new(executable);
            cmd.process_group(0);
            cmd
        };
        #[cfg(not(unix))]
        let mut child_command = Command::new(executable);
        let child = child_command
            .args(&command[1..])
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .spawn();
        match child {
            Ok(mut process) => {
                thread::sleep(Duration::from_millis(900));
                match process.try_wait() {
                    Ok(None) => {
                        return Ok(format!(
                            "Roblox Studio iniciado pelo Vinegar: {}",
                            command.join(" ")
                        ));
                    }
                    Ok(Some(status)) if status.success() => {
                        return Ok(format!(
                            "Comando do Vinegar concluído: {}",
                            command.join(" ")
                        ));
                    }
                    Ok(Some(status)) => {
                        failures.push(format!("{:?} (código {:?})", command, status.code()))
                    }
                    Err(problem) => failures.push(format!("{:?}: {problem}", command)),
                }
            }
            Err(problem) => failures.push(format!("{:?}: {problem}", command)),
        }
    }
    Err(error(format!(
        "Não foi possível iniciar o Roblox Studio pelo Vinegar.\n{}\n\nAbra o Vinegar manualmente ou informe o comando correto no campo de comando personalizado.",
        failures
            .iter()
            .map(|item| format!("• {item}"))
            .collect::<Vec<_>>()
            .join("\n")
    )))
}

fn newest(paths: impl IntoIterator<Item = PathBuf>) -> Option<PathBuf> {
    paths
        .into_iter()
        .filter_map(|path| {
            let modified = path.metadata().ok()?.modified().ok()?;
            Some((modified, path))
        })
        .max_by_key(|(modified, _)| *modified)
        .map(|(_, path)| path)
}

pub fn locate_studio(prefix: &Path) -> AppResult<(PathBuf, PathBuf)> {
    let prefix = prefix
        .canonicalize()
        .unwrap_or_else(|_| prefix.to_path_buf());
    let root = if prefix
        .parent()
        .and_then(Path::file_name)
        .is_some_and(|name| name == "prefixes")
    {
        prefix
            .parent()
            .and_then(Path::parent)
            .map(Path::to_path_buf)
    } else {
        None
    };
    if let Some(root) = root {
        let versions = root.join("versions");
        let candidates = fs::read_dir(versions)
            .ok()
            .into_iter()
            .flatten()
            .filter_map(Result::ok)
            .filter(|entry| entry.file_type().map(|kind| kind.is_dir()).unwrap_or(false))
            .map(|entry| entry.path().join("RobloxStudioBeta.exe"))
            .filter(|path| path.is_file());
        if let Some(exe) = newest(candidates) {
            let folder = exe.parent().unwrap_or(Path::new(".")).to_path_buf();
            return Ok((
                exe.canonicalize().unwrap_or(exe),
                folder.canonicalize().unwrap_or(folder),
            ));
        }
    }

    let users = prefix.join("drive_c").join("users");
    let mut candidates = Vec::new();
    if let Ok(entries) = fs::read_dir(users) {
        for user in entries.flatten() {
            let versions = user.path().join("AppData/Local/Roblox/Versions");
            if let Ok(dirs) = fs::read_dir(versions) {
                for version in dirs.flatten() {
                    let exe = version.path().join("RobloxStudioBeta.exe");
                    if exe.is_file() {
                        candidates.push(exe);
                    }
                }
            }
        }
    }
    let exe = newest(candidates).ok_or_else(|| error(
        "Não encontrei RobloxStudioBeta.exe. Abra o Vinegar uma vez para concluir a instalação do Studio e tente novamente."
    ))?;
    let folder = exe.parent().unwrap_or(Path::new(".")).to_path_buf();
    Ok((
        exe.canonicalize().unwrap_or(exe),
        folder.canonicalize().unwrap_or(folder),
    ))
}

pub fn studio_pids() -> Vec<i32> {
    let mut pids = Vec::new();
    let Ok(entries) = fs::read_dir("/proc") else {
        return pids;
    };
    for entry in entries.flatten() {
        let Some(name) = entry.file_name().to_str().map(ToOwned::to_owned) else {
            continue;
        };
        let Ok(pid) = name.parse::<i32>() else {
            continue;
        };
        let Ok(command_line) = fs::read(entry.path().join("cmdline")) else {
            continue;
        };
        let text = String::from_utf8_lossy(&command_line).to_ascii_lowercase();
        if text.contains("robloxstudiobeta.exe") && !text.contains("nicestudio") {
            pids.push(pid);
        }
    }
    pids.sort_unstable();
    pids
}

pub fn running_studio() -> bool {
    !studio_pids().is_empty()
}

pub fn sha256_file(path: &Path) -> AppResult<String> {
    let mut file = File::open(path)
        .map_err(|e| error(format!("Não foi possível abrir {}: {e}", path.display())))?;
    let mut digest = Sha256::new();
    let mut buffer = vec![0u8; 4 * 1024 * 1024];
    loop {
        let read = file
            .read(&mut buffer)
            .map_err(|e| error(format!("Falha ao calcular hash: {e}")))?;
        if read == 0 {
            break;
        }
        digest.update(&buffer[..read]);
    }
    Ok(format!("{:x}", digest.finalize()))
}

pub fn find_occurrences(path: &Path, needle: &[u8]) -> AppResult<Vec<u64>> {
    if needle.is_empty() {
        return Err(error("O marcador de busca não pode estar vazio."));
    }
    let mut file =
        File::open(path).map_err(|e| error(format!("Não foi possível abrir o executável: {e}")))?;
    let mut buffer = vec![0u8; CHUNK_SIZE];
    let mut carry = Vec::new();
    let mut base = 0u64;
    let mut hits = Vec::new();
    loop {
        let read = file
            .read(&mut buffer)
            .map_err(|e| error(format!("Falha ao ler o executável: {e}")))?;
        if read == 0 {
            break;
        }
        let mut data = carry.clone();
        data.extend_from_slice(&buffer[..read]);
        let mut offset = 0usize;
        while let Some(index) = data[offset..]
            .windows(needle.len())
            .position(|window| window == needle)
        {
            let absolute = base.saturating_sub(carry.len() as u64) + offset as u64 + index as u64;
            hits.push(absolute);
            offset += index + 1;
            if offset + needle.len() > data.len() {
                break;
            }
        }
        base += read as u64;
        let keep = needle.len().saturating_sub(1).min(data.len());
        carry.clear();
        carry.extend_from_slice(&data[data.len() - keep..]);
    }
    Ok(hits)
}

pub fn read_at(path: &Path, offset: u64, size: usize) -> AppResult<Vec<u8>> {
    let mut file =
        File::open(path).map_err(|e| error(format!("Não foi possível abrir o executável: {e}")))?;
    file.seek(SeekFrom::Start(offset)).map_err(|e| {
        error(format!(
            "Não foi possível localizar os bytes do executável: {e}"
        ))
    })?;
    let mut data = vec![0; size];
    file.read_exact(&mut data).map_err(|e| {
        error(format!(
            "Não foi possível ler o executável no deslocamento {offset}: {e}"
        ))
    })?;
    Ok(data)
}

pub fn write_at(path: &Path, offset: u64, data: &[u8]) -> AppResult<()> {
    // Replace the executable atomically so an interruption cannot leave a
    // partially written marker in the Wine prefix.
    let metadata = fs::metadata(path)
        .map_err(|e| error(format!("Não foi possível consultar o executável: {e}")))?;
    let end = offset
        .checked_add(data.len() as u64)
        .ok_or_else(|| error("Deslocamento inválido no executável."))?;
    if end > metadata.len() {
        return Err(error(
            "O deslocamento de gravação aponta para fora do executável.",
        ));
    }
    let parent = path
        .parent()
        .ok_or_else(|| error("Executável sem pasta pai."))?;
    let name = path
        .file_name()
        .and_then(|value| value.to_str())
        .unwrap_or("studio.exe");
    let nonce = std::time::SystemTime::now()
        .duration_since(std::time::UNIX_EPOCH)
        .unwrap_or_default()
        .as_nanos();
    let temporary = parent.join(format!(".{name}.{}.{}.patchtmp", std::process::id(), nonce));

    let original_permissions = metadata.permissions();
    let result = (|| {
        fs::copy(path, &temporary).map_err(|e| {
            error(format!(
                "Não foi possível criar cópia temporária do executável: {e}"
            ))
        })?;
        // A read-only executable can still be replaced in a writable prefix
        // directory. Temporarily grant owner write to the sibling copy only.
        #[cfg(unix)]
        {
            use std::os::unix::fs::PermissionsExt;
            let mut temporary_permissions = fs::metadata(&temporary)
                .map_err(|e| {
                    error(format!(
                        "Não foi possível consultar a cópia temporária: {e}"
                    ))
                })?
                .permissions();
            temporary_permissions.set_mode(temporary_permissions.mode() | 0o200);
            fs::set_permissions(&temporary, temporary_permissions)
                .map_err(|e| error(format!("Não foi possível preparar a cópia temporária: {e}")))?;
        }
        #[cfg(windows)]
        {
            let mut temporary_permissions = fs::metadata(&temporary)
                .map_err(|e| {
                    error(format!(
                        "Não foi possível consultar a cópia temporária: {e}"
                    ))
                })?
                .permissions();
            temporary_permissions.set_readonly(false);
            fs::set_permissions(&temporary, temporary_permissions)
                .map_err(|e| error(format!("Não foi possível preparar a cópia temporária: {e}")))?;
        }
        let mut file = OpenOptions::new()
            .read(true)
            .write(true)
            .open(&temporary)
            .map_err(|e| error(format!("Não foi possível abrir a cópia temporária: {e}")))?;
        file.seek(SeekFrom::Start(offset))
            .map_err(|e| error(format!("Falha ao posicionar na cópia temporária: {e}")))?;
        file.write_all(data)
            .map_err(|e| error(format!("Falha ao gravar a cópia temporária: {e}")))?;
        file.sync_all()
            .map_err(|e| error(format!("Falha ao sincronizar a cópia temporária: {e}")))?;
        drop(file);
        fs::set_permissions(&temporary, original_permissions).map_err(|e| {
            error(format!(
                "Não foi possível restaurar as permissões do executável: {e}"
            ))
        })?;
        fs::rename(&temporary, path).map_err(|e| {
            error(format!(
                "Não foi possível substituir o executável atomicamente: {e}"
            ))
        })?;
        if let Ok(directory) = File::open(parent) {
            let _ = directory.sync_all();
        }
        Ok(())
    })();
    if result.is_err() {
        let _ = fs::remove_file(&temporary);
    }
    result
}

fn rollback_markers(exe: &Path, offsets: &[u64], marker: &[u8; 10]) -> bool {
    let mut success = true;
    for offset in offsets.iter().rev() {
        if write_at(exe, *offset, marker).is_err() {
            success = false;
        }
    }
    success
}

pub fn atomic_write(path: &Path, data: &[u8]) -> AppResult<()> {
    let parent = path
        .parent()
        .ok_or_else(|| error("Destino sem pasta pai."))?;
    fs::create_dir_all(parent)
        .map_err(|e| error(format!("Não foi possível criar {}: {e}", parent.display())))?;
    let file_name = path
        .file_name()
        .and_then(|name| name.to_str())
        .unwrap_or("nicestudio");
    let temporary = parent.join(format!(".{file_name}.{}.tmp", std::process::id()));
    let permissions = fs::metadata(path)
        .ok()
        .map(|metadata| metadata.permissions());
    let result = (|| {
        let mut file = OpenOptions::new()
            .write(true)
            .create_new(true)
            .open(&temporary)
            .map_err(|e| error(format!("Não foi possível criar arquivo temporário: {e}")))?;
        if let Some(permissions) = permissions {
            file.set_permissions(permissions).ok();
        }
        file.write_all(data)
            .map_err(|e| error(format!("Falha ao gravar arquivo temporário: {e}")))?;
        file.sync_all()
            .map_err(|e| error(format!("Falha ao sincronizar arquivo temporário: {e}")))?;
        drop(file);
        fs::rename(&temporary, path)
            .map_err(|e| error(format!("Falha ao substituir {}: {e}", path.display())))?;
        if let Ok(directory) = File::open(parent) {
            let _ = directory.sync_all();
        }
        Ok(())
    })();
    if result.is_err() {
        let _ = fs::remove_file(&temporary);
    }
    result
}

fn acquire_lock(path: &Path) -> AppResult<File> {
    let parent = path
        .parent()
        .ok_or_else(|| error("Pasta de bloqueio inválida."))?;
    fs::create_dir_all(parent)
        .map_err(|e| error(format!("Não foi possível criar a pasta de estado: {e}")))?;
    let file = OpenOptions::new()
        .read(true)
        .write(true)
        .create(true)
        .open(path)
        .map_err(|e| {
            error(format!(
                "Não foi possível abrir o bloqueio do NiceStudio: {e}"
            ))
        })?;
    file.try_lock_exclusive()
        .map_err(|_| {
            error("Já existe outra operação do NiceStudio em andamento para este prefixo.")
        })
        .map(|_| file)
}

fn state_path(prefix: &Path, version_dir: &Path) -> PathBuf {
    let digest = Sha256::digest(prefix.to_string_lossy().as_bytes());
    let short = format!("{:x}", digest)[..16].to_string();
    state_home()
        .join("nicestudio-vinegar")
        .join(short)
        .join(version_dir.file_name().unwrap_or_default())
        .join("state.json")
}

fn read_package(package_path: &Path) -> AppResult<(BTreeMap<String, Vec<u8>>, Value)> {
    if !package_path.is_file() {
        return Err(error("Selecione um pacote .zip exportado pelo NiceStudio."));
    }
    let file = File::open(package_path)
        .map_err(|e| error(format!("Não foi possível abrir o pacote: {e}")))?;
    let mut archive = ZipArchive::new(file)
        .map_err(|_| error("O arquivo selecionado não é um pacote ZIP válido."))?;
    let mut metadata_bytes = Vec::new();
    {
        let mut member = archive
            .by_name("metadata.json")
            .map_err(|_| error("O pacote está incompleto: metadata.json ausente."))?;
        if member.size() > 2 * 1024 * 1024 {
            return Err(error("metadata.json excede o tamanho permitido."));
        }
        member
            .read_to_end(&mut metadata_bytes)
            .map_err(|e| error(format!("Não foi possível ler metadata.json: {e}")))?;
    }
    let metadata_text = String::from_utf8_lossy(&metadata_bytes);
    let metadata: Value = serde_json::from_str(metadata_text.trim_start_matches('\u{feff}'))
        .map_err(|e| error(format!("metadata.json inválido: {e}")))?;
    if metadata.get("Format").and_then(Value::as_str) != Some(PACKAGE_FORMAT) {
        return Err(error("Formato de pacote não reconhecido pelo NiceStudio."));
    }
    let mut contents = BTreeMap::new();
    for name in THEME_FILES {
        let mut bytes = Vec::new();
        let mut member = archive
            .by_name(name)
            .map_err(|_| error(format!("O pacote está incompleto: {name} ausente.")))?;
        if member.size() > MAX_THEME_BYTES {
            return Err(error(format!("{name} excede o tamanho máximo de 32 MiB.")));
        }
        member
            .read_to_end(&mut bytes)
            .map_err(|e| error(format!("Não foi possível ler {name}: {e}")))?;
        let parsed: Value = serde_json::from_slice(&bytes)
            .map_err(|e| error(format!("{name} contém JSON inválido: {e}")))?;
        if !parsed.is_object() || !parsed.get("Colors").is_some_and(Value::is_array) {
            return Err(error(format!(
                "{name} não parece ser um tema válido do Roblox Studio."
            )));
        }
        contents.insert(name.to_string(), bytes);
    }
    Ok((contents, metadata))
}

#[derive(Debug, Serialize, Deserialize, Default)]
#[serde(default)]
struct ThemeState {
    #[serde(rename = "Format")]
    format: String,
    exe: String,
    version_dir: String,
    exe_size: u64,
    offsets: Vec<u64>,
    original_sha256: String,
    original_marker_hex: String,
    patched_marker_hex: String,
    original_themes: HashMap<String, bool>,
    original_theme_sha256: HashMap<String, String>,
    theme_backup_dir: String,
    applied_utc: String,
    patched_sha256: Option<String>,
    package: Option<String>,
    last_applied_utc: Option<String>,
}

fn save_theme_state(path: &Path, state: &ThemeState) -> AppResult<()> {
    let bytes = serde_json::to_vec_pretty(state)
        .map_err(|e| error(format!("Não foi possível serializar o backup: {e}")))?;
    atomic_write(path, &bytes)
}

fn load_theme_state(path: &Path) -> AppResult<ThemeState> {
    let bytes = fs::read(path).map_err(|e| error(format!("Não foi possível ler o backup: {e}")))?;
    serde_json::from_slice(&bytes).map_err(|_| error("O arquivo de backup do NiceStudio está inválido. Ele foi preservado; nenhuma alteração foi feita."))
}

fn theme_directory(prefix: &Path) -> AppResult<PathBuf> {
    let root = prefix
        .canonicalize()
        .map_err(|e| error(format!("Não foi possível resolver o prefixo Vinegar: {e}")))?;
    let drive_c = root.join("drive_c").canonicalize().map_err(|e| {
        error(format!(
            "A pasta drive_c do Vinegar não está disponível: {e}"
        ))
    })?;
    if !drive_c.starts_with(&root) {
        return Err(error(
            "A pasta drive_c aponta para fora do prefixo Vinegar. Operação bloqueada.",
        ));
    }

    // Inspect existing ancestors before create_dir_all: do not create folders
    // through a symlink that escapes the selected Wine prefix.
    let mut cursor = drive_c.clone();
    for component in ["Platfor", "Base", "QtUI", "themes"] {
        cursor.push(component);
        match fs::symlink_metadata(&cursor) {
            Ok(metadata) if metadata.file_type().is_symlink() => {
                let resolved = cursor.canonicalize().map_err(|e| {
                    error(format!(
                        "Não foi possível validar o link {}: {e}",
                        cursor.display()
                    ))
                })?;
                if !resolved.starts_with(&drive_c) {
                    return Err(error(
                        "A pasta de temas contém um link simbólico que aponta para fora de drive_c. Operação bloqueada.",
                    ));
                }
            }
            Ok(metadata) if !metadata.is_dir() => {
                return Err(error(format!(
                    "O caminho de temas contém um arquivo onde deveria existir uma pasta: {}",
                    cursor.display()
                )));
            }
            Ok(_) => {}
            Err(problem) if problem.kind() == std::io::ErrorKind::NotFound => break,
            Err(problem) => {
                return Err(error(format!(
                    "Não foi possível consultar {}: {problem}",
                    cursor.display()
                )));
            }
        }
    }

    let target = drive_c.join("Platfor/Base/QtUI/themes");
    fs::create_dir_all(&target)
        .map_err(|e| error(format!("Não foi possível criar a pasta de temas: {e}")))?;
    let resolved = target
        .canonicalize()
        .map_err(|e| error(format!("Não foi possível validar a pasta de temas: {e}")))?;
    if !resolved.starts_with(&drive_c) {
        return Err(error(
            "A pasta de temas aponta por link simbólico para fora de drive_c. Operação bloqueada.",
        ));
    }
    Ok(resolved)
}

pub fn apply_package(package_path: &Path, prefix: &Path) -> AppResult<String> {
    if running_studio() {
        return Err(error("Feche o Roblox Studio antes de aplicar o tema."));
    }
    let prefix = prefix
        .canonicalize()
        .unwrap_or_else(|_| prefix.to_path_buf());
    if !prefix.join("drive_c").is_dir() {
        return Err(error(
            "A pasta selecionada não parece ser um prefixo Wine do Vinegar (drive_c ausente).",
        ));
    }
    let (exe, version_dir) = locate_studio(&prefix)?;
    let (themes, metadata) = read_package(package_path)?;
    let state_file = state_path(&prefix, &version_dir);
    let _lock = acquire_lock(&state_file.with_extension("lock"))?;
    let target_dir = theme_directory(&prefix)?;
    let backup_dir = state_file.parent().unwrap_or(Path::new(".")).join("backup");
    let theme_backup_dir = backup_dir.join("themes");

    let existing_state = state_file.is_file();
    let mut state = if existing_state {
        let state = load_theme_state(&state_file)?;
        if state.format != "NiceStudioVinegarState/1" {
            return Err(error(
                "O formato do backup de temas não é reconhecido. Nenhuma alteração foi feita.",
            ));
        }
        let current_size = fs::metadata(&exe)
            .map(|metadata| metadata.len())
            .unwrap_or_default();
        if current_size != state.exe_size {
            return Err(error(
                "O tamanho do executável mudou desde a criação do backup. Nenhuma alteração foi feita.",
            ));
        }
        if Path::new(&state.exe)
            .canonicalize()
            .unwrap_or_else(|_| PathBuf::from(&state.exe))
            != exe
        {
            return Err(error(
                "O backup pertence a outra versão do Studio. Restaure a versão anterior antes de aplicar nesta.",
            ));
        }
        if state.offsets.len() != 2
            || state
                .offsets
                .iter()
                .any(|offset| offset.checked_add(10).is_none_or(|end| end > current_size))
        {
            return Err(error(
                "O backup contém deslocamentos inválidos ou fora do executável. Nenhuma alteração foi feita.",
            ));
        }
        let expected_backup = theme_backup_dir
            .canonicalize()
            .map_err(|e| error(format!("A pasta original de backup está indisponível: {e}")))?;
        let recorded_backup = Path::new(&state.theme_backup_dir)
            .canonicalize()
            .map_err(|e| {
                error(format!(
                    "A pasta registrada no backup está indisponível: {e}"
                ))
            })?;
        if expected_backup != recorded_backup {
            return Err(error(
                "O backup aponta para uma pasta externa à área de estado do NiceStudio. Operação bloqueada por segurança.",
            ));
        }
        if THEME_FILES
            .iter()
            .any(|name| !state.original_themes.contains_key(*name))
        {
            return Err(error(
                "O backup não contém o estado dos temas originais. Nenhuma alteração foi feita.",
            ));
        }
        for name in THEME_FILES {
            if state.original_themes.get(name).copied().unwrap_or(false) {
                let backup_bytes = fs::read(theme_backup_dir.join(name))
                    .map_err(|e| error(format!("Backup de {name} ausente ou ilegível: {e}")))?;
                if let Some(expected_hash) = state.original_theme_sha256.get(name) {
                    let actual_hash = format!("{:x}", Sha256::digest(&backup_bytes));
                    if actual_hash.to_lowercase() != expected_hash.to_lowercase() {
                        return Err(error(format!(
                            "O backup de {name} não passou na verificação SHA-256. Nenhuma alteração foi feita."
                        )));
                    }
                }
            }
        }
        if state
            .offsets
            .iter()
            .any(|offset| read_at(&exe, *offset, 10).ok().as_deref() != Some(PATCHED_MARKER))
        {
            return Err(error(
                "O executável não corresponde ao backup registrado. Nenhuma alteração foi feita.",
            ));
        }
        if let Some(expected) = state.patched_sha256.as_deref() {
            if sha256_file(&exe)?.to_lowercase() != expected.to_lowercase() {
                return Err(error(
                    "O executável foi alterado desde a última aplicação. Restaure/reinstale essa versão antes de continuar.",
                ));
            }
        }
        state
    } else {
        let originals = find_occurrences(&exe, ORIGINAL_MARKER)?;
        let patched = find_occurrences(&exe, PATCHED_MARKER)?;
        if originals.len() != 2 || !patched.is_empty() {
            if patched.len() == 2 {
                return Err(error(
                    "O executável já está redirecionado, mas não há backup deste NiceStudio. Não vou alterar um patch desconhecido.",
                ));
            }
            return Err(error(format!(
                "Não encontrei exatamente 2 marcadores de tema no executável (encontrei {}). Esta versão pode ter mudado; nada foi alterado.",
                originals.len()
            )));
        }
        fs::create_dir_all(&theme_backup_dir)
            .map_err(|e| error(format!("Não foi possível criar o backup dos temas: {e}")))?;
        let mut original_themes = HashMap::new();
        let mut original_theme_sha256 = HashMap::new();
        for name in THEME_FILES {
            let current = target_dir.join(name);
            let existed = current.is_file();
            original_themes.insert(name.to_string(), existed);
            if existed {
                let bytes = fs::read(&current)
                    .map_err(|e| error(format!("Não foi possível criar backup de {name}: {e}")))?;
                original_theme_sha256
                    .insert(name.to_string(), format!("{:x}", Sha256::digest(&bytes)));
                atomic_write(&theme_backup_dir.join(name), &bytes)?;
            }
        }
        ThemeState {
            format: "NiceStudioVinegarState/1".into(),
            exe: exe.to_string_lossy().into_owned(),
            version_dir: version_dir.to_string_lossy().into_owned(),
            exe_size: fs::metadata(&exe)
                .map(|metadata| metadata.len())
                .unwrap_or_default(),
            offsets: originals,
            original_sha256: sha256_file(&exe)?,
            original_marker_hex: ORIGINAL_MARKER
                .iter()
                .map(|byte| format!("{byte:02x}"))
                .collect(),
            patched_marker_hex: PATCHED_MARKER
                .iter()
                .map(|byte| format!("{byte:02x}"))
                .collect(),
            original_themes,
            original_theme_sha256,
            theme_backup_dir: theme_backup_dir.to_string_lossy().into_owned(),
            applied_utc: Utc::now().to_rfc3339(),
            patched_sha256: None,
            package: None,
            last_applied_utc: None,
        }
    };

    let mut previous = HashMap::<String, Option<Vec<u8>>>::new();
    for name in THEME_FILES {
        let target = target_dir.join(name);
        previous.insert(name.to_string(), fs::read(&target).ok());
    }

    if !existing_state {
        save_theme_state(&state_file, &state)?;
    }

    let mut changed_offsets = Vec::new();
    let operation = (|| -> AppResult<()> {
        for name in THEME_FILES {
            atomic_write(&target_dir.join(name), &themes[name])?;
        }
        if !existing_state {
            for offset in &state.offsets {
                if read_at(&exe, *offset, 10)?.as_slice() != ORIGINAL_MARKER {
                    return Err(error(
                        "O executável mudou durante a aplicação. A operação foi cancelada.",
                    ));
                }
            }
            for offset in &state.offsets {
                write_at(&exe, *offset, PATCHED_MARKER)?;
                changed_offsets.push(*offset);
            }
        }
        if state
            .offsets
            .iter()
            .any(|offset| read_at(&exe, *offset, 10).ok().as_deref() != Some(PATCHED_MARKER))
        {
            return Err(error("A validação após a aplicação falhou."));
        }
        state.patched_sha256 = Some(sha256_file(&exe)?);
        state.package = Some(
            package_path
                .canonicalize()
                .unwrap_or_else(|_| package_path.to_path_buf())
                .to_string_lossy()
                .into_owned(),
        );
        state.last_applied_utc = Some(Utc::now().to_rfc3339());
        save_theme_state(&state_file, &state)?;
        Ok(())
    })();

    if let Err(problem) = operation {
        for offset in changed_offsets {
            if read_at(&exe, offset, 10).ok().as_deref() == Some(PATCHED_MARKER) {
                let _ = write_at(&exe, offset, ORIGINAL_MARKER);
            }
        }
        for name in THEME_FILES {
            if let Some(data) = previous.get(name) {
                let target = target_dir.join(name);
                if let Some(bytes) = data {
                    let _ = atomic_write(&target, bytes);
                } else {
                    let _ = fs::remove_file(target);
                }
            }
        }
        if !existing_state {
            let _ = fs::remove_file(&state_file);
            let _ = fs::remove_dir_all(&backup_dir);
        }
        return Err(problem);
    }

    let scheme = metadata
        .get("ScriptScheme")
        .and_then(Value::as_str)
        .unwrap_or("");
    let extra = if scheme.is_empty() {
        String::new()
    } else {
        format!(" Esquema de cores dos scripts: {scheme}.")
    };
    Ok(format!(
        "Tema aplicado ao Vinegar. Versão do Studio: {}.{} Backup em {}.",
        version_dir
            .file_name()
            .unwrap_or_default()
            .to_string_lossy(),
        extra,
        state_file.parent().unwrap_or(Path::new(".")).display()
    ))
}

pub fn restore(prefix: &Path) -> AppResult<String> {
    if running_studio() {
        return Err(error("Feche o Roblox Studio antes de restaurar."));
    }
    let prefix = prefix
        .canonicalize()
        .unwrap_or_else(|_| prefix.to_path_buf());
    let (exe, version_dir) = locate_studio(&prefix)?;
    let state_file = state_path(&prefix, &version_dir);
    let _lock = acquire_lock(&state_file.with_extension("lock"))?;
    if !state_file.is_file() {
        return Err(error(
            "Não existe backup do NiceStudio para esta versão do Studio.",
        ));
    }
    let state = load_theme_state(&state_file)?;
    if state.format != "NiceStudioVinegarState/1" {
        return Err(error(
            "O formato do backup de temas não é reconhecido. O backup foi preservado.",
        ));
    }
    let current_size = fs::metadata(&exe)
        .map(|metadata| metadata.len())
        .unwrap_or_default();
    if current_size != state.exe_size {
        return Err(error(
            "O tamanho do executável mudou desde a criação do backup. O backup foi preservado.",
        ));
    }
    let saved_exe = Path::new(&state.exe)
        .canonicalize()
        .unwrap_or_else(|_| PathBuf::from(&state.exe));
    if saved_exe != exe {
        return Err(error(
            "O backup aponta para outro executável. Nenhum arquivo foi alterado.",
        ));
    }
    if state.offsets.len() != 2
        || state
            .offsets
            .iter()
            .any(|offset| offset.checked_add(10).is_none_or(|end| end > current_size))
    {
        return Err(error(
            "O backup dos deslocamentos é inválido ou aponta para fora do executável.",
        ));
    }
    if let Some(expected) = state.patched_sha256.as_deref() {
        if sha256_file(&exe)?.to_lowercase() != expected.to_lowercase() {
            return Err(error(
                "O executável mudou depois da aplicação (por exemplo, uma atualização do Vinegar/Roblox). Por segurança, não vou restaurar bytes sobre uma versão diferente. O backup foi mantido.",
            ));
        }
    }

    let mut previous_markers = Vec::new();
    for offset in &state.offsets {
        let current = read_at(&exe, *offset, 10)?;
        if current.as_slice() != PATCHED_MARKER && current.as_slice() != ORIGINAL_MARKER {
            return Err(error(
                "O executável contém bytes inesperados. Restauração cancelada; backup mantido.",
            ));
        }
        previous_markers.push(current);
    }

    let state_parent = state_file.parent().unwrap_or(Path::new("."));
    let expected_backup_dir = state_parent.join("backup").join("themes");
    let saved_backup_dir = PathBuf::from(&state.theme_backup_dir);
    let expected_canonical = expected_backup_dir.canonicalize().map_err(|e| {
        error(format!(
            "A pasta de backup de temas não está disponível: {e}"
        ))
    })?;
    let saved_canonical = saved_backup_dir.canonicalize().map_err(|e| {
        error(format!(
            "A pasta registrada no backup não está disponível: {e}"
        ))
    })?;
    if saved_canonical != expected_canonical {
        return Err(error(
            "O backup aponta para uma pasta externa à área de estado do NiceStudio. Restauração bloqueada por segurança.",
        ));
    }

    let target_dir = theme_directory(&prefix)?;
    let mut backup_themes = HashMap::<String, Option<Vec<u8>>>::new();
    let mut previous_themes = HashMap::<String, Option<Vec<u8>>>::new();
    for name in THEME_FILES {
        let existed = state.original_themes.get(name).ok_or_else(|| {
            error(format!(
                "O backup não informa se {name} existia originalmente. O backup foi preservado."
            ))
        })?;
        let target = target_dir.join(name);
        previous_themes.insert(name.to_string(), fs::read(&target).ok());
        if *existed {
            let backup_path = expected_backup_dir.join(name);
            let bytes = fs::read(&backup_path)
                .map_err(|e| error(format!("Não foi possível ler o backup de {name}: {e}")))?;
            if let Some(expected_hash) = state.original_theme_sha256.get(name) {
                let actual_hash = format!("{:x}", Sha256::digest(&bytes));
                if actual_hash.to_lowercase() != expected_hash.to_lowercase() {
                    return Err(error(format!(
                        "O backup de {name} não passou na verificação SHA-256. Nenhuma alteração foi feita."
                    )));
                }
            }
            backup_themes.insert(name.to_string(), Some(bytes));
        } else {
            backup_themes.insert(name.to_string(), None);
        }
    }

    // Restore the executable only after validating every backup file and its checksum.
    // If any atomic replacement fails, put every already-restored marker back.
    let mut restored_offsets = Vec::<u64>::new();
    for (offset, previous) in state.offsets.iter().zip(previous_markers.iter()) {
        if previous.as_slice() == PATCHED_MARKER {
            if let Err(problem) = write_at(&exe, *offset, ORIGINAL_MARKER) {
                let rollback_ok = rollback_markers(&exe, &restored_offsets, PATCHED_MARKER);
                return Err(error(format!(
                    "Não foi possível restaurar o marcador no executável: {problem}. {}",
                    if rollback_ok {
                        "Os marcadores anteriores foram recolocados; o backup foi mantido."
                    } else {
                        "A tentativa de recolocar todos os marcadores falhou. Não abra o Studio; preserve o backup para recuperação."
                    }
                )));
            }
            restored_offsets.push(*offset);
        }
    }
    let restored_hash = match sha256_file(&exe) {
        Ok(hash) => hash,
        Err(problem) => {
            let rollback_ok = rollback_markers(&exe, &restored_offsets, PATCHED_MARKER);
            return Err(error(format!(
                "Não foi possível verificar o hash após a restauração: {problem}. {}",
                if rollback_ok {
                    "Os marcadores anteriores foram recolocados; o backup foi mantido."
                } else {
                    "A tentativa de recolocar todos os marcadores falhou. Não abra o Studio; preserve o backup para recuperação."
                }
            )));
        }
    };
    if !state.original_sha256.is_empty()
        && restored_hash.to_lowercase() != state.original_sha256.to_lowercase()
    {
        let rollback_ok = rollback_markers(&exe, &restored_offsets, PATCHED_MARKER);
        return Err(error(format!(
            "Os marcadores foram restaurados, mas o hash original não confere. {}",
            if rollback_ok {
                "O patch foi recolocado e o backup foi mantido para inspeção."
            } else {
                "A tentativa de recolocar todos os marcadores falhou. Não abra o Studio; preserve o backup para recuperação."
            }
        )));
    }

    let mut restored_files = Vec::new();
    for name in THEME_FILES {
        let target = target_dir.join(name);
        let result = match backup_themes.get(name).and_then(Option::as_ref) {
            Some(bytes) => atomic_write(&target, bytes),
            None => match fs::remove_file(&target) {
                Ok(()) => Ok(()),
                Err(problem) if problem.kind() == std::io::ErrorKind::NotFound => Ok(()),
                Err(problem) => Err(error(format!(
                    "Não foi possível remover {}: {problem}",
                    target.display()
                ))),
            },
        };
        if let Err(problem) = result {
            for changed in restored_files {
                if let Some(previous) = previous_themes.get(&changed).and_then(Option::as_ref) {
                    let _ = atomic_write(&target_dir.join(&changed), previous);
                } else {
                    let _ = fs::remove_file(target_dir.join(&changed));
                }
            }
            // Return the executable markers to the exact state captured before restore.
            for (offset, previous) in state.offsets.iter().zip(previous_markers.iter()) {
                let _ = write_at(&exe, *offset, previous);
            }
            return Err(problem);
        }
        restored_files.push(name.to_string());
    }

    fs::remove_file(&state_file)
        .map_err(|e| error(format!("Os temas foram restaurados, mas o estado de backup não pôde ser removido: {e}. Preserve a pasta de backup.")))?;
    Ok("Roblox Studio restaurado. Os temas anteriores passaram pela verificação de integridade e foram recuperados.".into())
}

// --------------------------------------------------------------------------- CPU monitor

#[derive(Debug, Clone)]
pub struct CpuReport {
    pub process_count: usize,
    pub usage_percent: f64,
    pub stopped_millis: u64,
}

pub fn parse_proc_cpu_total(raw: &str) -> Option<u64> {
    let line = raw.lines().next()?;
    let mut fields = line.split_whitespace();
    if fields.next()? != "cpu" {
        return None;
    }
    // Linux reports guest and guest_nice inside user/nice already; do not count them twice.
    let counters: Vec<u64> = fields
        .take(8)
        .map(|field| field.parse::<u64>().ok())
        .collect::<Option<Vec<_>>>()?;
    if counters.is_empty() {
        return None;
    }
    counters
        .into_iter()
        .try_fold(0u64, |sum, value| sum.checked_add(value))
}

#[cfg(target_os = "linux")]
fn read_total_cpu() -> Option<u64> {
    let raw = fs::read_to_string("/proc/stat").ok()?;
    parse_proc_cpu_total(&raw)
}

pub fn parse_proc_stat(raw: &str) -> Option<(u64, char, u64)> {
    let end = raw.rfind(')')?;
    let fields: Vec<&str> = raw.get(end + 2..)?.split_whitespace().collect();
    if fields.len() < 20 {
        return None;
    }
    let state = fields[0].chars().next()?;
    let user = fields[11].parse::<u64>().ok()?;
    let system = fields[12].parse::<u64>().ok()?;
    let start_time = fields[19].parse::<u64>().ok()?;
    Some((user.saturating_add(system), state, start_time))
}

#[cfg(target_os = "linux")]
fn read_process_stats(pid: i32) -> Option<(u64, char, u64)> {
    let raw = fs::read_to_string(format!("/proc/{pid}/stat")).ok()?;
    parse_proc_stat(&raw)
}

pub fn should_throttle(delta_total: u64, used: u64, allowed: f64) -> bool {
    delta_total > 0 && used > 0 && (used as f64) > allowed
}

pub fn process_can_be_stopped(state: char) -> bool {
    matches!(state, 'R' | 'S')
}

pub fn process_sample_is_still_eligible(
    sample: Option<(u64, char, u64)>,
    expected_start_time: u64,
) -> bool {
    sample.is_some_and(|(_, state, start_time)| {
        start_time == expected_start_time && process_can_be_stopped(state)
    })
}

#[cfg(target_os = "linux")]
fn cpu_cap_lock_path() -> PathBuf {
    state_home().join("nicestudio-vinegar").join("cpu-cap.lock")
}

#[cfg(target_os = "linux")]
fn resume_processes(stopped: &mut HashMap<i32, u64>) {
    for (pid, expected_start_time) in stopped.drain() {
        // Do not send SIGCONT to an unrelated process if the original PID was reused.
        let same_process = read_process_stats(pid)
            .is_some_and(|(_, _, start_time)| start_time == expected_start_time);
        if same_process {
            unsafe {
                libc::kill(pid, libc::SIGCONT);
            }
        }
    }
}

#[cfg(target_os = "linux")]
pub fn cpu_cap_loop(
    limit_percent: f64,
    stop: Arc<AtomicBool>,
    reports: Option<Sender<CpuReport>>,
) -> AppResult<()> {
    if !Path::new("/proc/stat").is_file() {
        return Err(error(
            "O limite de CPU está disponível apenas no Linux (/proc/stat não encontrado).",
        ));
    }
    let limit = parse_limit(&limit_percent.to_string(), CPU_LIMIT_DEFAULT);
    let _lock = acquire_lock(&cpu_cap_lock_path())?;
    let mut previous_total = read_total_cpu().unwrap_or(0);
    let mut previous = HashMap::<i32, (u64, u64)>::new();
    let mut stopped = HashMap::<i32, u64>::new();
    let mut last_report = Instant::now() - Duration::from_secs(2);

    while !stop.load(Ordering::Relaxed) {
        let cycle_start = Instant::now();
        thread::sleep(Duration::from_millis(100));
        if stop.load(Ordering::Relaxed) {
            break;
        }

        let current_total = read_total_cpu().unwrap_or(previous_total);
        let delta_total = current_total.saturating_sub(previous_total);
        let pids = studio_pids();
        let mut current = HashMap::<i32, (u64, char, u64)>::new();
        for pid in pids {
            if let Some(stats) = read_process_stats(pid) {
                current.insert(pid, stats);
            }
        }

        let mut used = 0u64;
        for (pid, (ticks, _state, start_time)) in &current {
            let old = previous
                .get(pid)
                .filter(|(_, previous_start)| previous_start == start_time)
                .map(|(previous_ticks, _)| *previous_ticks)
                .unwrap_or(*ticks);
            used = used.saturating_add(ticks.saturating_sub(old));
        }
        previous.clear();
        previous.extend(
            current
                .iter()
                .map(|(pid, (ticks, _, start_time))| (*pid, (*ticks, *start_time))),
        );
        previous_total = current_total;

        stopped.retain(|pid, start_time| {
            current
                .get(pid)
                .is_some_and(|(_, _, current_start)| current_start == start_time)
        });
        let allowed = delta_total as f64 * (limit / 100.0);
        let mut stopped_millis = 0u64;

        if should_throttle(delta_total, used, allowed) {
            let fraction = (1.0 - allowed / used as f64).clamp(0.0, 0.90);
            let pause = Duration::from_secs_f64(0.1 * fraction);
            for (pid, (_, state, start_time)) in &current {
                if !process_can_be_stopped(*state) {
                    continue;
                }
                // Re-read /proc immediately before SIGSTOP to reduce PID-reuse/state races.
                if !process_sample_is_still_eligible(read_process_stats(*pid), *start_time) {
                    continue;
                }
                let result = unsafe { libc::kill(*pid, libc::SIGSTOP) };
                if result == 0 {
                    stopped.insert(*pid, *start_time);
                }
            }
            let deadline = Instant::now() + pause;
            while Instant::now() < deadline && !stop.load(Ordering::Relaxed) {
                thread::sleep(Duration::from_millis(5));
            }
            stopped_millis = pause.as_millis() as u64;
            resume_processes(&mut stopped);
        }

        if last_report.elapsed() >= Duration::from_secs(1) {
            if let Some(sender) = &reports {
                let percent = if delta_total > 0 {
                    100.0 * used as f64 / delta_total as f64
                } else {
                    0.0
                };
                let _ = sender.send(CpuReport {
                    process_count: current.len(),
                    usage_percent: percent,
                    stopped_millis,
                });
            }
            last_report = Instant::now();
        }

        let elapsed = cycle_start.elapsed();
        if elapsed < Duration::from_millis(100) {
            thread::sleep(Duration::from_millis(100) - elapsed);
        }
    }

    resume_processes(&mut stopped);
    Ok(())
}

// --------------------------------------------------------------------------- Font handling

const FONT_PREFIXES: [&str; 4] = [
    "BuilderSans-",
    "BuilderMono-",
    "BuilderExtended-",
    "FiraMono-",
];

fn be_u16(data: &[u8], offset: usize) -> Option<u16> {
    Some(u16::from_be_bytes(
        data.get(offset..offset + 2)?.try_into().ok()?,
    ))
}
fn be_u32(data: &[u8], offset: usize) -> Option<u32> {
    Some(u32::from_be_bytes(
        data.get(offset..offset + 4)?.try_into().ok()?,
    ))
}

pub fn font_family_from_data(data: &[u8]) -> Option<String> {
    if data.len() < 12 || data.starts_with(b"ttcf") {
        return None;
    }
    let table_count = be_u16(data, 4)? as usize;
    if table_count == 0 || data.len() < 12usize.checked_add(table_count.checked_mul(16)?)? {
        return None;
    }

    let mut name_offset = None;
    for index in 0..table_count {
        let record = 12 + index * 16;
        if data.get(record..record + 4)? == b"name" {
            name_offset = Some(be_u32(data, record + 8)? as usize);
            break;
        }
    }
    let base = name_offset?;
    let count = be_u16(data, base + 2)? as usize;
    let string_base = base.checked_add(be_u16(data, base + 4)? as usize)?;
    let mut family16: Option<(u8, String)> = None;
    let mut family1: Option<(u8, String)> = None;

    for index in 0..count {
        let record = base.checked_add(6)?.checked_add(index.checked_mul(12)?)?;
        if record + 12 > data.len() {
            break;
        }
        let platform = be_u16(data, record)?;
        let encoding = be_u16(data, record + 2)?;
        let language = be_u16(data, record + 4)?;
        let name_id = be_u16(data, record + 6)?;
        if name_id != 1 && name_id != 16 {
            continue;
        }
        let length = be_u16(data, record + 8)? as usize;
        let offset = be_u16(data, record + 10)? as usize;
        let start = string_base.checked_add(offset)?;
        let raw = data.get(start..start.checked_add(length)?)?;
        let decoded = if platform == 0 || platform == 3 {
            let words = raw
                .chunks_exact(2)
                .map(|pair| u16::from_be_bytes([pair[0], pair[1]]));
            char::decode_utf16(words)
                .map(|value| value.unwrap_or('\u{fffd}'))
                .collect::<String>()
        } else if platform == 1 && encoding == 0 {
            raw.iter().map(|byte| char::from(*byte)).collect::<String>()
        } else {
            continue;
        };
        let family = decoded.replace('\0', "").trim().to_string();
        if family.is_empty() {
            continue;
        }
        let score = if platform == 3 && language == 0x0409 {
            8
        } else if platform == 3 {
            4
        } else if platform == 0 {
            2
        } else {
            1
        };
        let bucket = if name_id == 16 {
            &mut family16
        } else {
            &mut family1
        };
        if bucket
            .as_ref()
            .is_none_or(|(old_score, _)| score > *old_score)
        {
            *bucket = Some((score, family));
        }
    }
    family16.or(family1).map(|(_, family)| family)
}

pub fn font_family_from_file(path: &Path) -> Option<String> {
    fs::read(path)
        .ok()
        .and_then(|data| font_family_from_data(&data))
}

fn font_targets(version_dir: &Path) -> Vec<PathBuf> {
    let Ok(version_root) = version_dir.canonicalize() else {
        return Vec::new();
    };
    let mut targets = Vec::new();
    for subfolder in ["StudioFonts", "content/fonts"] {
        let folder = version_root.join(subfolder);
        let Ok(real_folder) = folder.canonicalize() else {
            continue;
        };
        if !real_folder.starts_with(&version_root) {
            continue;
        }
        let Ok(entries) = fs::read_dir(&real_folder) else {
            continue;
        };
        for entry in entries.flatten() {
            let Ok(kind) = entry.file_type() else {
                continue;
            };
            // Do not follow file symlinks from a Wine prefix into arbitrary locations.
            if !kind.is_file() {
                continue;
            }
            let path = entry.path();
            let extension = path
                .extension()
                .and_then(|ext| ext.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            if extension != "ttf" && extension != "otf" {
                continue;
            }
            let name = path
                .file_name()
                .and_then(|name| name.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            if FONT_PREFIXES
                .iter()
                .any(|prefix| name.starts_with(&prefix.to_ascii_lowercase()))
            {
                if let Ok(real_path) = path.canonicalize() {
                    if real_path.starts_with(&version_root) && real_path.is_file() {
                        targets.push(real_path);
                    }
                }
            }
        }
    }
    targets.sort();
    targets.dedup();
    targets
}

fn global_settings_files(prefix: &Path) -> Vec<PathBuf> {
    let drive_c = prefix.join("drive_c");
    let Ok(drive_root) = drive_c.canonicalize() else {
        return Vec::new();
    };
    let users = drive_root.join("users");
    let Ok(real_users) = users.canonicalize() else {
        return Vec::new();
    };
    if !real_users.starts_with(&drive_root) {
        return Vec::new();
    }
    let Ok(entries) = fs::read_dir(real_users) else {
        return Vec::new();
    };
    let mut files = Vec::new();
    for entry in entries.flatten() {
        let Ok(kind) = entry.file_type() else {
            continue;
        };
        if !kind.is_dir() {
            continue;
        }
        let path = entry
            .path()
            .join("AppData/Local/Roblox/GlobalSettings_13.xml");
        let Ok(metadata) = fs::symlink_metadata(&path) else {
            continue;
        };
        if metadata.file_type().is_symlink() || !metadata.is_file() {
            continue;
        }
        if let Ok(real_path) = path.canonicalize() {
            if real_path.starts_with(&drive_root) {
                files.push(real_path);
            }
        }
    }
    files.sort();
    files.dedup();
    files
}

fn escape_xml_text(value: &str) -> String {
    value
        .replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
        .replace('"', "&quot;")
        .replace('\'', "&apos;")
}

pub fn replace_qfont_family(xml: &str, family: &str) -> String {
    let safe_family = escape_xml_text(family);
    let mut output = String::with_capacity(xml.len());
    let mut cursor = 0usize;
    while let Some(relative_start) = xml[cursor..].find("<QFont") {
        let start = cursor + relative_start;
        output.push_str(&xml[cursor..start]);
        let Some(relative_open_end) = xml[start..].find('>') else {
            output.push_str(&xml[start..]);
            return output;
        };
        let open_end = start + relative_open_end + 1;
        let Some(relative_close) = xml[open_end..].find("</QFont>") else {
            output.push_str(&xml[start..]);
            return output;
        };
        let close_start = open_end + relative_close;
        let value = &xml[open_end..close_start];
        if let Some(comma) = value.find(',') {
            let old_family = &value[..comma];
            if old_family != safe_family {
                output.push_str(&xml[start..open_end]);
                output.push_str(&safe_family);
                output.push_str(&value[comma..]);
                output.push_str("</QFont>");
            } else {
                output.push_str(&xml[start..close_start + "</QFont>".len()]);
            }
        } else {
            output.push_str(&xml[start..close_start + "</QFont>".len()]);
        }
        cursor = close_start + "</QFont>".len();
    }
    output.push_str(&xml[cursor..]);
    output
}

#[derive(Debug, Serialize, Deserialize, Default)]
struct FontManifest {
    #[serde(rename = "Format", default)]
    format: String,
    #[serde(default)]
    files: Vec<String>,
    #[serde(default)]
    global_settings: Vec<String>,
    #[serde(default)]
    files_sha256: HashMap<String, String>,
    #[serde(default)]
    global_settings_sha256: HashMap<String, String>,
    #[serde(default)]
    applied_files_sha256: HashMap<String, String>,
    #[serde(default)]
    applied_global_settings_sha256: HashMap<String, String>,
    #[serde(default)]
    family: String,
    #[serde(default)]
    source_file: String,
    #[serde(default)]
    applied_utc: String,
}

fn safe_relative(value: &str) -> AppResult<PathBuf> {
    let path = Path::new(value);
    if value.trim().is_empty()
        || path.is_absolute()
        || path
            .components()
            .any(|part| !matches!(part, Component::Normal(_)))
    {
        return Err(error(
            "O manifesto de fontes contém um caminho inválido. O backup foi preservado.",
        ));
    }
    Ok(path.to_path_buf())
}

fn safe_child(root: &Path, relative: &str) -> AppResult<PathBuf> {
    let relative_path = safe_relative(relative)?;
    let root = root
        .canonicalize()
        .map_err(|e| error(format!("Pasta de backup indisponível: {e}")))?;
    let candidate = root.join(relative_path);
    if candidate.exists() {
        let resolved = candidate
            .canonicalize()
            .map_err(|e| error(format!("Caminho de backup inválido: {e}")))?;
        if !resolved.starts_with(&root) {
            return Err(error(
                "O caminho do manifesto aponta para fora da pasta de backup. O backup foi preservado.",
            ));
        }
        Ok(resolved)
    } else {
        let parent = candidate
            .parent()
            .ok_or_else(|| error("Caminho de backup inválido."))?;
        fs::create_dir_all(parent)
            .map_err(|e| error(format!("Não foi possível criar pasta de backup: {e}")))?;
        let resolved_parent = parent
            .canonicalize()
            .map_err(|e| error(format!("Pasta de backup inválida: {e}")))?;
        if !resolved_parent.starts_with(&root) {
            return Err(error(
                "O caminho do manifesto aponta para fora da pasta de backup. O backup foi preservado.",
            ));
        }
        Ok(candidate)
    }
}

fn save_font_manifest(path: &Path, manifest: &FontManifest) -> AppResult<()> {
    let bytes = serde_json::to_vec_pretty(manifest).map_err(|e| {
        error(format!(
            "Não foi possível salvar o manifesto de fontes: {e}"
        ))
    })?;
    atomic_write(path, &bytes)
}

fn load_font_manifest(path: &Path) -> AppResult<FontManifest> {
    let bytes = fs::read(path)
        .map_err(|e| error(format!("Não foi possível ler o manifesto de fontes: {e}")))?;
    let manifest: FontManifest = serde_json::from_slice(&bytes).map_err(|_| {
        error("O manifesto de backup de fontes está inválido. O backup foi preservado.")
    })?;
    if manifest.format != "NiceStudioVinegarFonts/1" {
        return Err(error(
            "O formato do manifesto de fontes não é reconhecido. O backup foi preservado.",
        ));
    }
    for item in manifest.files.iter().chain(manifest.global_settings.iter()) {
        safe_relative(item)?;
    }
    Ok(manifest)
}

pub fn apply_font(
    prefix: &Path,
    font_file: &Path,
    requested_family: Option<&str>,
) -> AppResult<String> {
    if running_studio() {
        return Err(error("Feche o Roblox Studio antes de aplicar a fonte."));
    }
    let prefix = prefix
        .canonicalize()
        .unwrap_or_else(|_| prefix.to_path_buf());
    if !prefix.join("drive_c").is_dir() {
        return Err(error(
            "A pasta selecionada não parece ser um prefixo Wine do Vinegar (drive_c ausente).",
        ));
    }
    let (_exe, version_dir) = locate_studio(&prefix)?;
    let lock_state = state_path(&prefix, &version_dir);
    let _lock = acquire_lock(&lock_state.with_extension("lock"))?;
    let font_file = font_file
        .canonicalize()
        .unwrap_or_else(|_| font_file.to_path_buf());
    if !font_file.is_file() {
        return Err(error(format!(
            "Arquivo de fonte não encontrado: {}",
            font_file.display()
        )));
    }
    let extension = font_file
        .extension()
        .and_then(|ext| ext.to_str())
        .unwrap_or("")
        .to_ascii_lowercase();
    if extension != "ttf" && extension != "otf" {
        return Err(error(
            "Escolha um arquivo de fonte .ttf ou .otf individual.",
        ));
    }
    let data =
        fs::read(&font_file).map_err(|e| error(format!("Não foi possível ler a fonte: {e}")))?;
    if data.len() < 12
        || data
            .get(0..4)
            .is_none_or(|sig| sig != b"\0\x01\0\0" && sig != b"OTTO" && sig != b"true")
    {
        return Err(error(
            "O arquivo selecionado não parece ser uma fonte TTF/OTF individual válida. Coleções .ttc não são suportadas.",
        ));
    }
    let detected = font_family_from_data(&data);
    let family = requested_family
        .map(str::trim)
        .filter(|value| !value.is_empty())
        .map(ToOwned::to_owned)
        .or(detected)
        .unwrap_or_else(|| {
            font_file
                .file_stem()
                .unwrap_or_default()
                .to_string_lossy()
                .into_owned()
        });
    if family.chars().count() > 128 || family.chars().any(char::is_control) {
        return Err(error(
            "O nome da família da fonte é inválido: use até 128 caracteres sem caracteres de controle.",
        ));
    }

    let targets = font_targets(&version_dir);
    let global_files = global_settings_files(&prefix);
    if targets.is_empty() && global_files.is_empty() {
        return Err(error(
            "Não encontrei arquivos de fonte do Roblox Studio nesta versão do Vinegar.",
        ));
    }
    let state_dir = state_path(&prefix, &version_dir)
        .parent()
        .unwrap_or(Path::new("."))
        .to_path_buf();
    let backup_dir = state_dir.join("fonts-backup");
    fs::create_dir_all(&backup_dir)
        .map_err(|e| error(format!("Não foi possível criar backup de fontes: {e}")))?;
    let manifest_path = backup_dir.join("manifest.json");
    let mut manifest = if manifest_path.is_file() {
        load_font_manifest(&manifest_path)?
    } else {
        FontManifest {
            format: "NiceStudioVinegarFonts/1".into(),
            ..Default::default()
        }
    };

    let version_backup = backup_dir.join("version");
    let prefix_backup = backup_dir.join("prefix");
    fs::create_dir_all(&version_backup)
        .map_err(|e| error(format!("Não foi possível criar backup de fontes: {e}")))?;
    fs::create_dir_all(&prefix_backup).map_err(|e| {
        error(format!(
            "Não foi possível criar backup de preferências: {e}"
        ))
    })?;
    let mut replaced = 0usize;
    let mut failed = Vec::new();
    for target in targets {
        let relative = target
            .strip_prefix(&version_dir)
            .unwrap()
            .to_string_lossy()
            .replace('\\', "/");
        let backup_file = safe_child(&version_backup, &relative)?;
        if !backup_file.is_file() {
            if manifest.files.contains(&relative) {
                return Err(error(format!(
                    "O manifesto já registra {relative}, mas seu backup original está ausente. Não vou criar um backup usando a fonte possivelmente modificada que está instalada."
                )));
            }
            let original = fs::read(&target).map_err(|e| {
                error(format!(
                    "Não foi possível fazer backup de {}: {e}",
                    target.display()
                ))
            })?;
            atomic_write(&backup_file, &original)?;
        }
        let backup_bytes = fs::read(&backup_file).map_err(|e| {
            error(format!(
                "Não foi possível validar o backup de {}: {e}",
                target.display()
            ))
        })?;
        let backup_hash = format!("{:x}", Sha256::digest(&backup_bytes));
        if let Some(saved_hash) = manifest.files_sha256.get(&relative) {
            if saved_hash != &backup_hash {
                return Err(error(format!(
                    "O backup da fonte {} não passou na verificação SHA-256. Nenhuma alteração foi feita.",
                    target.display()
                )));
            }
        } else {
            manifest.files_sha256.insert(relative.clone(), backup_hash);
        }
        if !manifest.files.contains(&relative) {
            manifest.files.push(relative.clone());
        }
        manifest
            .applied_files_sha256
            .insert(relative.clone(), format!("{:x}", Sha256::digest(&data)));
        save_font_manifest(&manifest_path, &manifest)?;
        match atomic_write(&target, &data) {
            Ok(()) => replaced += 1,
            Err(problem) => failed.push(problem.to_string()),
        }
    }

    let drive_c = prefix
        .join("drive_c")
        .canonicalize()
        .map_err(|e| error(format!("Não foi possível localizar drive_c: {e}")))?;
    let mut changed_global = 0usize;
    for settings in global_files {
        let relative = settings
            .strip_prefix(&drive_c)
            .unwrap()
            .to_string_lossy()
            .replace('\\', "/");
        let backup_file = safe_child(&prefix_backup, &relative)?;
        if !backup_file.is_file() {
            if manifest.global_settings.contains(&relative) {
                return Err(error(format!(
                    "O manifesto já registra as preferências {relative}, mas seu backup original está ausente. Não vou criar um backup usando as configurações possivelmente modificadas que estão instaladas."
                )));
            }
            let original = fs::read(&settings).map_err(|e| {
                error(format!(
                    "Não foi possível fazer backup de {}: {e}",
                    settings.display()
                ))
            })?;
            atomic_write(&backup_file, &original)?;
        }
        let backup_bytes = fs::read(&backup_file).map_err(|e| {
            error(format!(
                "Não foi possível validar o backup de {}: {e}",
                settings.display()
            ))
        })?;
        let backup_hash = format!("{:x}", Sha256::digest(&backup_bytes));
        if let Some(saved_hash) = manifest.global_settings_sha256.get(&relative) {
            if saved_hash != &backup_hash {
                return Err(error(format!(
                    "O backup de preferências {} não passou na verificação SHA-256. Nenhuma alteração foi feita.",
                    settings.display()
                )));
            }
        } else {
            manifest
                .global_settings_sha256
                .insert(relative.clone(), backup_hash);
        }
        if !manifest.global_settings.contains(&relative) {
            manifest.global_settings.push(relative.clone());
        }
        save_font_manifest(&manifest_path, &manifest)?;
        let old = fs::read_to_string(&settings).unwrap_or_else(|_| {
            String::from_utf8_lossy(&fs::read(&settings).unwrap_or_default()).into_owned()
        });
        let updated = replace_qfont_family(&old, &family);
        let applied_bytes = updated.as_bytes();
        manifest.applied_global_settings_sha256.insert(
            relative.clone(),
            format!("{:x}", Sha256::digest(applied_bytes)),
        );
        save_font_manifest(&manifest_path, &manifest)?;
        if updated != old {
            match atomic_write(&settings, applied_bytes) {
                Ok(()) => changed_global += 1,
                Err(problem) => failed.push(problem.to_string()),
            }
        }
    }

    manifest.family = family.clone();
    manifest.source_file = font_file
        .file_name()
        .unwrap_or_default()
        .to_string_lossy()
        .into_owned();
    manifest.applied_utc = Utc::now().to_rfc3339();
    save_font_manifest(&manifest_path, &manifest)?;

    if replaced == 0 && changed_global == 0 && !failed.is_empty() {
        return Err(error(format!(
            "Não foi possível aplicar a fonte:\n{}",
            failed.join("\n")
        )));
    }
    let mut message = format!(
        "Fonte \"{family}\" aplicada ao Roblox Studio ({replaced} arquivo(s) de fonte substituído(s), {changed_global} preferência(s) atualizada(s)). Originais guardados em {}.",
        backup_dir.display()
    );
    if !failed.is_empty() {
        message.push_str(&format!(
            "\nAlguns arquivos não puderam ser alterados:\n{}",
            failed.join("\n")
        ));
    }
    Ok(message)
}

pub fn restore_fonts(prefix: &Path) -> AppResult<String> {
    if running_studio() {
        return Err(error("Feche o Roblox Studio antes de restaurar as fontes."));
    }
    let prefix = prefix
        .canonicalize()
        .unwrap_or_else(|_| prefix.to_path_buf());
    let (_exe, version_dir) = locate_studio(&prefix)?;
    let lock_state = state_path(&prefix, &version_dir);
    let _lock = acquire_lock(&lock_state.with_extension("lock"))?;
    let state_dir = lock_state.parent().unwrap_or(Path::new(".")).to_path_buf();
    let backup_dir = state_dir.join("fonts-backup");
    let manifest_path = backup_dir.join("manifest.json");
    if !manifest_path.is_file() {
        return Err(error(
            "Não existe backup de fontes do NiceStudio para esta versão do Studio.",
        ));
    }
    let manifest = load_font_manifest(&manifest_path)?;

    // Validate all backups and currently-applied targets before touching any file.
    let version_root = version_dir.canonicalize().map_err(|e| {
        error(format!(
            "A pasta da versão do Studio não está disponível: {e}"
        ))
    })?;
    let drive_c_root = prefix
        .join("drive_c")
        .canonicalize()
        .map_err(|e| error(format!("A pasta drive_c não está disponível: {e}")))?;
    let mut font_restores = Vec::<(PathBuf, Vec<u8>)>::new();
    for relative in &manifest.files {
        let backup = safe_child(&backup_dir.join("version"), relative)?;
        if !backup.is_file() {
            return Err(error(format!(
                "Backup de fonte ausente: {relative}. O manifesto foi preservado."
            )));
        }
        let target_relative = safe_relative(relative)?;
        let target = version_root.join(&target_relative);
        let target_meta = fs::symlink_metadata(&target)
            .map_err(|e| error(format!("O arquivo de fonte atual {relative} não está disponível: {e}. O backup foi preservado.")))?;
        if target_meta.file_type().is_symlink() || !target_meta.is_file() {
            return Err(error(format!(
                "O destino de fonte {relative} foi substituído por um link ou deixou de ser um arquivo regular. Restauração bloqueada."
            )));
        }
        let resolved_target = target.canonicalize().map_err(|e| {
            error(format!(
                "Não foi possível validar o destino {relative}: {e}"
            ))
        })?;
        if !resolved_target.starts_with(&version_root) {
            return Err(error(format!(
                "O destino de fonte {relative} aponta para fora da versão do Studio. Restauração bloqueada."
            )));
        }
        let bytes = fs::read(&backup)
            .map_err(|e| error(format!("Não foi possível ler backup de {relative}: {e}")))?;
        let original_hash = manifest.files_sha256.get(relative).ok_or_else(|| {
            error(format!(
                "Este backup de fonte é de uma versão anterior e não contém o hash original de {relative}. Reaplique a mesma fonte na aba Fontes para migrar o manifesto; o backup original será preservado."
            ))
        })?;
        let backup_hash = format!("{:x}", Sha256::digest(&bytes));
        if !backup_hash.eq_ignore_ascii_case(original_hash) {
            return Err(error(format!(
                "O backup de fonte {relative} não passou na verificação SHA-256. Nenhum arquivo foi alterado."
            )));
        }
        let applied_hash = manifest.applied_files_sha256.get(relative)
            .ok_or_else(|| error(format!("Este backup de fonte é de uma versão anterior e não registra o hash aplicado de {relative}. Reaplique a mesma fonte na aba Fontes para migrar o manifesto antes de restaurar.")))?;
        let current_hash = sha256_file(&resolved_target)?;
        if !current_hash.eq_ignore_ascii_case(applied_hash)
            && !current_hash.eq_ignore_ascii_case(original_hash)
        {
            return Err(error(format!(
                "O arquivo de fonte {relative} mudou desde a aplicação (por exemplo, após atualização do Studio). Restauração bloqueada; backup preservado."
            )));
        }
        font_restores.push((resolved_target, bytes));
    }
    let mut settings_restores = Vec::<(PathBuf, Vec<u8>)>::new();
    for relative in &manifest.global_settings {
        let backup = safe_child(&backup_dir.join("prefix"), relative)?;
        if !backup.is_file() {
            return Err(error(format!(
                "Backup de preferências ausente: {relative}. O manifesto foi preservado."
            )));
        }
        let target_relative = safe_relative(relative)?;
        let target = drive_c_root.join(&target_relative);
        let target_meta = fs::symlink_metadata(&target)
            .map_err(|e| error(format!("O arquivo de preferências atual {relative} não está disponível: {e}. O backup foi preservado.")))?;
        if target_meta.file_type().is_symlink() || !target_meta.is_file() {
            return Err(error(format!(
                "O destino de preferências {relative} foi substituído por um link ou deixou de ser um arquivo regular. Restauração bloqueada."
            )));
        }
        let resolved_target = target.canonicalize().map_err(|e| {
            error(format!(
                "Não foi possível validar o destino {relative}: {e}"
            ))
        })?;
        if !resolved_target.starts_with(&drive_c_root) {
            return Err(error(format!(
                "O destino de preferências {relative} aponta para fora do prefixo Wine. Restauração bloqueada."
            )));
        }
        let bytes = fs::read(&backup)
            .map_err(|e| error(format!("Não foi possível ler backup de {relative}: {e}")))?;
        let original_hash = manifest.global_settings_sha256.get(relative)
            .ok_or_else(|| error(format!("Este backup de preferências é de uma versão anterior e não contém o hash original de {relative}. Reaplique a mesma fonte para migrar o manifesto antes de restaurar.")))?;
        let backup_hash = format!("{:x}", Sha256::digest(&bytes));
        if !backup_hash.eq_ignore_ascii_case(original_hash) {
            return Err(error(format!(
                "O backup de preferências {relative} não passou na verificação SHA-256. Nenhum arquivo foi alterado."
            )));
        }
        let applied_hash = manifest.applied_global_settings_sha256.get(relative)
            .ok_or_else(|| error(format!("Este backup de preferências é de uma versão anterior e não registra o hash aplicado de {relative}. Reaplique a mesma fonte na aba Fontes para migrar o manifesto antes de restaurar.")))?;
        let current_hash = sha256_file(&resolved_target)?;
        if !current_hash.eq_ignore_ascii_case(applied_hash)
            && !current_hash.eq_ignore_ascii_case(original_hash)
        {
            return Err(error(format!(
                "O arquivo de preferências {relative} mudou desde a aplicação. Restauração bloqueada; backup preservado."
            )));
        }
        settings_restores.push((resolved_target, bytes));
    }

    let mut restored_targets = Vec::<(PathBuf, Option<Vec<u8>>)>::new();
    for (target, bytes) in font_restores.iter().chain(settings_restores.iter()) {
        let previous = fs::read(target).ok();
        if let Err(problem) = atomic_write(target, bytes) {
            for (changed_path, old_bytes) in restored_targets.into_iter().rev() {
                if let Some(old_bytes) = old_bytes {
                    let _ = atomic_write(&changed_path, &old_bytes);
                } else {
                    let _ = fs::remove_file(changed_path);
                }
            }
            return Err(problem);
        }
        restored_targets.push((target.clone(), previous));
    }
    fs::remove_dir_all(&backup_dir).map_err(|e| {
        error(format!(
            "Fontes restauradas, mas o backup não pôde ser limpo: {e}"
        ))
    })?;
    Ok(format!(
        "Fontes originais do Roblox Studio restauradas ({} arquivo(s) de fonte e {} preferência(s)).",
        font_restores.len(),
        settings_restores.len()
    ))
}

pub fn describe_applied_font(prefix: Option<&Path>) -> String {
    let Some(prefix) = prefix else {
        return "Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado).".into();
    };
    let Ok((_exe, version_dir)) = locate_studio(prefix) else {
        return "Nenhuma fonte personalizada aplicada nesta versão do Studio.".into();
    };
    let manifest_path = state_path(prefix, &version_dir)
        .parent()
        .unwrap_or(Path::new("."))
        .join("fonts-backup")
        .join("manifest.json");
    load_font_manifest(&manifest_path)
        .map(|manifest| {
            format!(
                "Fonte aplicada no Studio: {} ({}).",
                manifest.family, manifest.source_file
            )
        })
        .unwrap_or_else(|_| "Nenhuma fonte personalizada aplicada nesta versão do Studio.".into())
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::io::Write;
    use tempfile::tempdir;
    use zip::write::SimpleFileOptions;

    #[test]
    fn parse_limit_clamps_and_accepts_decimal_comma() {
        assert_eq!(parse_limit("12,5", 20.0), 12.5);
        assert_eq!(parse_limit("-10", 20.0), 1.0);
        assert_eq!(parse_limit("150", 20.0), 100.0);
        assert_eq!(parse_limit("NaN", 20.0), 20.0);
        assert_eq!(parse_limit("invalid", 35.0), 35.0);
    }

    #[test]
    fn xdg_paths_ignore_relative_values() {
        let fallback = PathBuf::from("/home/test/.config");
        assert_eq!(xdg_dir("NICESTUDIO_TEST_XDG", fallback.clone()), fallback);
        unsafe {
            env::set_var("NICESTUDIO_TEST_XDG", "relative/path");
        }
        assert_eq!(xdg_dir("NICESTUDIO_TEST_XDG", fallback.clone()), fallback);
        unsafe {
            env::remove_var("NICESTUDIO_TEST_XDG");
        }
    }

    #[test]
    fn parse_cpu_counters_exclude_guest_double_counting() {
        let sample = "cpu 100 20 30 400 5 6 7 8 10 11\ncpu0 1 2 3 4 5 6 7 8 9 10";
        assert_eq!(parse_proc_cpu_total(sample), Some(576));
        assert_eq!(parse_proc_cpu_total("cpu invalid 1 2"), None);
        assert_eq!(parse_proc_cpu_total("cpu"), None);
        assert_eq!(parse_proc_cpu_total("notcpu 1 2 3"), None);
    }

    #[test]
    fn parse_proc_stat_handles_parentheses_in_process_name() {
        let fields = [
            "R", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "21", "4", "15", "16", "17",
            "18", "19", "20", "999",
        ];
        let raw = format!("42 (Roblox Studio (Beta)) {}", fields.join(" "));
        assert_eq!(parse_proc_stat(&raw), Some((25, 'R', 999)));
        assert_eq!(parse_proc_stat("not a proc stat"), None);
    }

    #[test]
    fn cpu_monitor_rechecks_pid_start_time_before_signalling() {
        assert!(process_sample_is_still_eligible(Some((10, 'R', 123)), 123));
        assert!(process_sample_is_still_eligible(Some((10, 'S', 123)), 123));
        assert!(!process_sample_is_still_eligible(Some((10, 'R', 124)), 123));
        assert!(!process_sample_is_still_eligible(Some((10, 'T', 123)), 123));
        assert!(!process_sample_is_still_eligible(None, 123));
    }

    #[test]
    fn cpu_monitor_does_not_stop_pre_stopped_or_zombie_processes() {
        assert!(!process_can_be_stopped('T'));
        assert!(!process_can_be_stopped('t'));
        assert!(!process_can_be_stopped('Z'));
        assert!(!process_can_be_stopped('D'));
        assert!(process_can_be_stopped('R'));
        assert!(process_can_be_stopped('S'));
    }

    #[test]
    fn cpu_monitor_only_throttles_with_valid_samples() {
        assert!(!should_throttle(0, 500, 0.0));
        assert!(!should_throttle(100, 0, 20.0));
        assert!(!should_throttle(100, 10, 20.0));
        assert!(should_throttle(100, 25, 20.0));
    }

    #[test]
    fn atomic_write_replaces_file_and_preserves_permissions() {
        let temp = tempdir().unwrap();
        let target = temp.path().join("sample.font");
        fs::write(&target, b"old").unwrap();
        #[cfg(unix)]
        {
            use std::os::unix::fs::PermissionsExt;
            fs::set_permissions(&target, fs::Permissions::from_mode(0o644)).unwrap();
        }
        atomic_write(&target, b"new").unwrap();
        assert_eq!(fs::read(&target).unwrap(), b"new");
        #[cfg(unix)]
        {
            use std::os::unix::fs::PermissionsExt;
            assert_eq!(
                fs::metadata(&target).unwrap().permissions().mode() & 0o777,
                0o644
            );
        }
    }

    #[cfg(unix)]
    #[test]
    fn executable_patch_preserves_read_only_permissions() {
        use std::os::unix::fs::PermissionsExt;
        let temp = tempdir().unwrap();
        let target = temp.path().join("RobloxStudioBeta.exe");
        fs::write(&target, b"before-marker-after").unwrap();
        fs::set_permissions(&target, fs::Permissions::from_mode(0o444)).unwrap();

        write_at(&target, 7, b"PATCH!").unwrap();
        assert_eq!(fs::read(&target).unwrap(), b"before-PATCH!-after");
        assert_eq!(
            fs::metadata(&target).unwrap().permissions().mode() & 0o777,
            0o444
        );
    }

    #[test]
    fn rollback_restores_already_patched_markers_after_a_failed_multi_marker_operation() {
        let temp = tempdir().unwrap();
        let target = temp.path().join("RobloxStudioBeta.exe");
        let original = b"HEADER:/PlatformMIDDLE:/PlatformTAIL";
        fs::write(&target, original).unwrap();
        let offsets = find_occurrences(&target, ORIGINAL_MARKER).unwrap();
        assert_eq!(offsets.len(), 2);
        write_at(&target, offsets[0], PATCHED_MARKER).unwrap();

        assert!(rollback_markers(&target, &[offsets[0]], PATCHED_MARKER));
        let bytes = fs::read(&target).unwrap();
        assert_eq!(read_at(&target, offsets[0], 10).unwrap(), PATCHED_MARKER);
        assert_eq!(read_at(&target, offsets[1], 10).unwrap(), ORIGINAL_MARKER);
        assert_ne!(bytes, original);
    }

    #[test]
    fn executable_patch_is_atomic_and_bounds_checked() {
        let temp = tempdir().unwrap();
        let target = temp.path().join("RobloxStudioBeta.exe");
        let original = b"before-marker-after";
        fs::write(&target, original).unwrap();
        write_at(&target, 7, b"PATCH!").unwrap();
        assert_eq!(fs::read(&target).unwrap(), b"before-PATCH!-after");
        assert!(write_at(&target, 99, b"outside").is_err());
        assert_eq!(fs::read(&target).unwrap(), b"before-PATCH!-after");
        assert!(!fs::read_dir(temp.path()).unwrap().any(|entry| {
            entry
                .unwrap()
                .file_name()
                .to_string_lossy()
                .ends_with(".patchtmp")
        }));
    }

    #[test]
    fn find_occurrences_checks_across_eight_megabyte_boundary() {
        let temp = tempdir().unwrap();
        let target = temp.path().join("large.bin");
        let boundary = 8 * 1024 * 1024;
        let mut bytes = vec![b'a'; boundary - 2];
        bytes.extend_from_slice(b"xyz");
        bytes.extend_from_slice(b"zzzzzzzzzz");
        bytes.extend_from_slice(b"xyz");
        fs::write(&target, bytes).unwrap();
        assert_eq!(
            find_occurrences(&target, b"xyz").unwrap(),
            vec![(boundary - 2) as u64, (boundary + 11) as u64]
        );
    }

    #[cfg(unix)]
    #[test]
    fn theme_directory_rejects_external_symlink_without_creating_outside_folders() {
        use std::os::unix::fs::symlink;
        let temp = tempdir().unwrap();
        let prefix = temp.path().join("prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c")).unwrap();
        let external = temp.path().join("external");
        fs::create_dir_all(&external).unwrap();
        symlink(&external, prefix.join("drive_c/Platfor")).unwrap();

        assert!(theme_directory(&prefix).is_err());
        assert!(!external.join("Base").exists());
    }

    #[cfg(unix)]
    #[test]
    fn font_discovery_ignores_symlinks_outside_the_studio_version() {
        use std::os::unix::fs::symlink;
        let temp = tempdir().unwrap();
        let version = temp.path().join("version");
        let fonts = version.join("StudioFonts");
        fs::create_dir_all(&fonts).unwrap();
        fs::write(fonts.join("BuilderSans-Regular.ttf"), b"inside font").unwrap();
        let external = temp.path().join("outside.ttf");
        fs::write(&external, b"external font").unwrap();
        symlink(&external, fonts.join("BuilderSans-External.ttf")).unwrap();

        let found = font_targets(&version);
        assert_eq!(found.len(), 1);
        assert_eq!(found[0].file_name().unwrap(), "BuilderSans-Regular.ttf");
    }

    #[test]
    fn font_manifest_rejects_path_traversal() {
        assert!(safe_relative("../outside.ttf").is_err());
        assert!(safe_relative("/etc/passwd").is_err());
        assert!(safe_relative("version/../../outside.ttf").is_err());
        assert!(safe_relative("StudioFonts/BuilderSans-Regular.ttf").is_ok());
    }

    #[test]
    fn qfont_replacement_keeps_other_attributes() {
        let xml = "<QFont name=\"Studio\">BuilderSans,10,-1,5,50,0,0,0,0,0</QFont>";
        let updated = replace_qfont_family(xml, "Noto Sans");
        assert!(updated.contains("Noto Sans,10,-1,5,50,0,0,0,0,0"));
        assert_eq!(replace_qfont_family(&updated, "Noto Sans"), updated);

        let escaped = replace_qfont_family(xml, "Noto & <Sans> \"JP\" 'Book'");
        assert!(escaped.contains("Noto &amp; &lt;Sans&gt; &quot;JP&quot; &apos;Book&apos;,"));
        assert_eq!(
            replace_qfont_family(&escaped, "Noto & <Sans> \"JP\" 'Book'"),
            escaped
        );
    }

    #[test]
    fn qfont_replacement_escapes_xml_metacharacters_and_is_idempotent() {
        let xml = "<QFont name=\"Studio\">BuilderSans,10,-1,5,50,0,0,0,0,0</QFont>";
        let family = "Noto & <Sans> \"JP\" 'Book'";
        let updated = replace_qfont_family(xml, family);
        assert!(updated.contains("Noto &amp; &lt;Sans&gt; &quot;JP&quot; &apos;Book&apos;,"));
        assert_eq!(replace_qfont_family(&updated, family), updated);
    }

    #[test]
    fn invalid_or_collection_font_is_rejected() {
        assert_eq!(font_family_from_data(b"ttcfinvalid data"), None);
        assert_eq!(font_family_from_data(b"not a font at all"), None);
    }

    #[test]
    fn command_parser_preserves_quoted_arguments() {
        assert_eq!(
            parse_command("flatpak run org.vinegarhq.Vinegar").unwrap(),
            vec!["flatpak", "run", "org.vinegarhq.Vinegar"]
        );
        assert_eq!(
            parse_command("env FOO='hello world' vinegar").unwrap(),
            vec!["env", "FOO=hello world", "vinegar"]
        );
        assert!(parse_command("   ").is_err());
    }

    fn make_package(path: &Path) {
        let file = File::create(path).unwrap();
        let mut archive = ZipArchiveWriter::new(file);
        let options = SimpleFileOptions::default();
        archive.start_file("metadata.json", options).unwrap();
        archive
            .write_all(br#"{"Format":"NiceStudioVinegarPackage/1","ScriptScheme":"Test"}"#)
            .unwrap();
        for name in THEME_FILES {
            archive.start_file(name, options).unwrap();
            archive.write_all(br#"{"Colors":[]}"#).unwrap();
        }
        archive.finish().unwrap();
    }

    use zip::ZipWriter as ZipArchiveWriter;

    static ENV_LOCK: std::sync::Mutex<()> = std::sync::Mutex::new(());

    fn set_test_state_home(path: &Path) -> Option<std::ffi::OsString> {
        let previous = env::var_os("XDG_STATE_HOME");
        unsafe {
            env::set_var("XDG_STATE_HOME", path);
        }
        previous
    }

    fn restore_test_state_home(previous: Option<std::ffi::OsString>) {
        match previous {
            Some(value) => unsafe {
                env::set_var("XDG_STATE_HOME", value);
            },
            None => unsafe {
                env::remove_var("XDG_STATE_HOME");
            },
        }
    }

    fn make_test_font() -> Vec<u8> {
        let family: Vec<u8> = "Noto Sans"
            .encode_utf16()
            .flat_map(u16::to_be_bytes)
            .collect();
        let mut data = vec![0u8; 12 + 16 + 6 + 12 + family.len()];
        data[0..4].copy_from_slice(&[0, 1, 0, 0]);
        data[4..6].copy_from_slice(&1u16.to_be_bytes());
        data[12..16].copy_from_slice(b"name");
        data[20..24].copy_from_slice(&(28u32).to_be_bytes());
        data[24..28].copy_from_slice(&(18u32).to_be_bytes());
        data[28..30].copy_from_slice(&0u16.to_be_bytes());
        data[30..32].copy_from_slice(&1u16.to_be_bytes());
        data[32..34].copy_from_slice(&18u16.to_be_bytes());
        data[34..36].copy_from_slice(&3u16.to_be_bytes());
        data[36..38].copy_from_slice(&1u16.to_be_bytes());
        data[38..40].copy_from_slice(&0x0409u16.to_be_bytes());
        data[40..42].copy_from_slice(&1u16.to_be_bytes());
        data[42..44].copy_from_slice(&(family.len() as u16).to_be_bytes());
        data[44..46].copy_from_slice(&0u16.to_be_bytes());
        data[46..].copy_from_slice(&family);
        data
    }

    #[test]
    fn font_name_reader_parses_utf16_family() {
        let data = make_test_font();
        assert_eq!(font_family_from_data(&data).as_deref(), Some("Noto Sans"));
    }

    #[test]
    fn package_validation_and_theme_apply_restore_round_trip() {
        let temp = tempdir().unwrap();
        let _env_guard = ENV_LOCK
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        let previous = set_test_state_home(&temp.path().join("state"));
        let root = temp.path();
        let prefix = root.join("data/vinegar/prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c")).unwrap();
        let version = root.join("data/vinegar/versions/version-test");
        fs::create_dir_all(&version).unwrap();
        let exe = version.join("RobloxStudioBeta.exe");
        let original = b"HEADER:/PlatformMIDDLE:/PlatformTAIL";
        fs::write(&exe, original).unwrap();

        let theme_dir = prefix.join("drive_c/Platfor/Base/QtUI/themes");
        fs::create_dir_all(&theme_dir).unwrap();
        fs::write(theme_dir.join(THEME_FILES[0]), b"original-dark").unwrap();

        let package = root.join("theme.zip");
        make_package(&package);
        let (contents, metadata) = read_package(&package).unwrap();
        assert_eq!(contents.len(), 2);
        assert_eq!(metadata["ScriptScheme"], "Test");

        apply_package(&package, &prefix).unwrap();
        apply_package(&package, &prefix).unwrap(); // Reapply without replacing the original rollback copy.
        assert_eq!(
            fs::read(theme_dir.join(THEME_FILES[0])).unwrap(),
            br#"{"Colors":[]}"#
        );

        let restored = restore(&prefix).unwrap();
        assert!(restored.contains("restaurado"));
        assert_eq!(fs::read(&exe).unwrap(), original);
        assert_eq!(
            fs::read(theme_dir.join(THEME_FILES[0])).unwrap(),
            b"original-dark"
        );
        assert!(!theme_dir.join(THEME_FILES[1]).exists());
        restore_test_state_home(previous);
    }

    #[test]
    fn restore_rejects_corrupted_theme_backup_before_changing_executable() {
        let temp = tempdir().unwrap();
        let _env_guard = ENV_LOCK
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        let previous = set_test_state_home(&temp.path().join("state"));
        let prefix = temp.path().join("data/vinegar/prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c")).unwrap();
        let version = temp.path().join("data/vinegar/versions/version-test");
        fs::create_dir_all(&version).unwrap();
        let exe = version.join("RobloxStudioBeta.exe");
        let original = b"HEADER:/PlatformMIDDLE:/PlatformTAIL";
        fs::write(&exe, original).unwrap();
        let theme_dir = prefix.join("drive_c/Platfor/Base/QtUI/themes");
        fs::create_dir_all(&theme_dir).unwrap();
        fs::write(theme_dir.join(THEME_FILES[0]), b"original-dark").unwrap();
        let package = temp.path().join("theme.zip");
        make_package(&package);
        apply_package(&package, &prefix).unwrap();

        let canonical_prefix = prefix.canonicalize().unwrap();
        let backup_dir = state_path(&canonical_prefix, &version)
            .parent()
            .unwrap()
            .join("backup/themes");
        fs::write(backup_dir.join(THEME_FILES[0]), b"tampered backup").unwrap();
        assert!(restore(&prefix).is_err());
        let current_exe = fs::read(&exe).unwrap();
        assert!(
            current_exe
                .windows(PATCHED_MARKER.len())
                .any(|window| window == PATCHED_MARKER)
        );
        assert_eq!(
            fs::read(theme_dir.join(THEME_FILES[0])).unwrap(),
            br#"{"Colors":[]}"#
        );
        restore_test_state_home(previous);
    }

    #[test]
    fn restore_rejects_backup_path_outside_state_directory() {
        let temp = tempdir().unwrap();
        let _env_guard = ENV_LOCK
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        let previous = set_test_state_home(&temp.path().join("state"));
        let prefix = temp.path().join("data/vinegar/prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c")).unwrap();
        let version = temp.path().join("data/vinegar/versions/version-test");
        fs::create_dir_all(&version).unwrap();
        let exe = version.join("RobloxStudioBeta.exe");
        let original = b"HEADER:/PlatformMIDDLE:/PlatformTAIL";
        fs::write(&exe, original).unwrap();
        let package = temp.path().join("theme.zip");
        make_package(&package);
        apply_package(&package, &prefix).unwrap();

        let canonical_prefix = prefix.canonicalize().unwrap();
        let state_file = state_path(&canonical_prefix, &version);
        let mut state: Value = serde_json::from_slice(&fs::read(&state_file).unwrap()).unwrap();
        state["theme_backup_dir"] =
            Value::String(temp.path().join("external").to_string_lossy().into_owned());
        atomic_write(&state_file, &serde_json::to_vec_pretty(&state).unwrap()).unwrap();

        assert!(restore(&prefix).is_err());
        let current_exe = fs::read(&exe).unwrap();
        assert!(
            current_exe
                .windows(PATCHED_MARKER.len())
                .any(|window| window == PATCHED_MARKER)
        );
        restore_test_state_home(previous);
    }

    #[test]
    fn font_apply_and_restore_is_transactionally_reversible() {
        let temp = tempdir().unwrap();
        let _env_guard = ENV_LOCK
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        let previous = set_test_state_home(&temp.path().join("state"));
        let prefix = temp.path().join("data/vinegar/prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c/users/test/AppData/Local/Roblox")).unwrap();
        let version = temp.path().join("data/vinegar/versions/version-test");
        fs::create_dir_all(version.join("StudioFonts")).unwrap();
        let exe = version.join("RobloxStudioBeta.exe");
        fs::write(&exe, b"placeholder executable").unwrap();

        let font_target = version.join("StudioFonts/BuilderSans-Regular.ttf");
        fs::write(&font_target, b"original-font-bytes").unwrap();
        let xml = prefix.join("drive_c/users/test/AppData/Local/Roblox/GlobalSettings_13.xml");
        fs::write(
            &xml,
            "<QFont name=\"Studio\">BuilderSans,10,-1,5,50,0,0,0,0,0</QFont>",
        )
        .unwrap();

        let font_file = temp.path().join("chosen.ttf");
        fs::write(&font_file, make_test_font()).unwrap();
        apply_font(&prefix, &font_file, None).unwrap();
        assert_eq!(
            fs::read(&font_target).unwrap(),
            fs::read(&font_file).unwrap()
        );
        assert!(
            fs::read_to_string(&xml)
                .unwrap()
                .contains("Noto Sans,10,-1,5,50,0,0,0,0,0")
        );

        let result = restore_fonts(&prefix).unwrap();
        assert!(result.contains("restauradas"));
        assert_eq!(fs::read(&font_target).unwrap(), b"original-font-bytes");
        assert!(
            fs::read_to_string(&xml)
                .unwrap()
                .contains("BuilderSans,10,-1,5,50,0,0,0,0,0")
        );
        restore_test_state_home(previous);
    }

    #[test]
    fn font_restore_refuses_to_overwrite_externally_modified_studio_file() {
        let temp = tempdir().unwrap();
        let _env_guard = ENV_LOCK
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        let previous = set_test_state_home(&temp.path().join("state"));
        let prefix = temp.path().join("data/vinegar/prefixes/studio");
        fs::create_dir_all(prefix.join("drive_c/users/test/AppData/Local/Roblox")).unwrap();
        let version = temp.path().join("data/vinegar/versions/version-test");
        fs::create_dir_all(version.join("StudioFonts")).unwrap();
        fs::write(
            version.join("RobloxStudioBeta.exe"),
            b"placeholder executable",
        )
        .unwrap();

        let font_target = version.join("StudioFonts/BuilderSans-Regular.ttf");
        fs::write(&font_target, b"original-font-bytes").unwrap();
        let xml = prefix.join("drive_c/users/test/AppData/Local/Roblox/GlobalSettings_13.xml");
        fs::write(
            &xml,
            "<QFont name=\"Studio\">BuilderSans,10,-1,5,50,0,0,0,0,0</QFont>",
        )
        .unwrap();
        let font_file = temp.path().join("chosen.ttf");
        fs::write(&font_file, make_test_font()).unwrap();
        apply_font(&prefix, &font_file, None).unwrap();

        fs::write(&font_target, b"externally-updated-font").unwrap();
        assert!(restore_fonts(&prefix).is_err());
        assert_eq!(fs::read(&font_target).unwrap(), b"externally-updated-font");
        assert!(xml.exists());
        assert!(
            state_path(&prefix.canonicalize().unwrap(), &version)
                .parent()
                .unwrap()
                .join("fonts-backup/manifest.json")
                .is_file()
        );
        restore_test_state_home(previous);
    }

    #[test]
    fn invalid_theme_package_is_rejected_without_extracting_paths() {
        let temp = tempdir().unwrap();
        let package = temp.path().join("invalid.zip");
        let file = File::create(&package).unwrap();
        let mut archive = ZipArchiveWriter::new(file);
        archive
            .start_file("../outside.txt", SimpleFileOptions::default())
            .unwrap();
        archive.write_all(b"not written to filesystem").unwrap();
        archive.finish().unwrap();
        assert!(read_package(&package).is_err());
        assert!(!temp.path().join("outside.txt").exists());
    }
}

#[cfg(not(target_os = "linux"))]
pub fn cpu_cap_loop(
    _limit_percent: f64,
    _stop: Arc<AtomicBool>,
    _reports: Option<Sender<CpuReport>>,
) -> AppResult<()> {
    Err(error(
        "O monitor de CPU do Roblox Studio está disponível somente no Linux.",
    ))
}

#[cfg(target_os = "linux")]
fn probe_command(program: &str, arguments: &[&str]) -> Option<String> {
    let executable = which(program)?;
    let output = Command::new(executable).args(arguments).output().ok()?;
    if !output.status.success() {
        return None;
    }
    let text = String::from_utf8_lossy(&output.stdout).trim().to_string();
    (!text.is_empty()).then_some(text)
}

#[cfg(target_os = "linux")]
fn first_meaningful_line(value: Option<String>) -> String {
    value
        .map(|text| text.lines().take(8).collect::<Vec<_>>().join("\n"))
        .filter(|text| !text.trim().is_empty())
        .unwrap_or_else(|| "não disponível (ferramenta ausente ou sem acesso)".into())
}

#[cfg(target_os = "linux")]
fn readonly_status(path: &Path) -> &'static str {
    match fs::metadata(path) {
        Ok(metadata) if metadata.permissions().readonly() => "marcado como somente leitura",
        Ok(_) => "sem atributo de somente leitura",
        Err(_) => "não foi possível consultar permissões",
    }
}

#[cfg(target_os = "linux")]
pub fn diagnostics_report(explicit_prefix: Option<&Path>) -> String {
    use std::fmt::Write as FmtWrite;

    let mut report = String::new();
    let _ = writeln!(report, "NiceStudio — diagnóstico avançado Linux");
    let _ = writeln!(report, "Versão: {}", env!("CARGO_PKG_VERSION"));
    let _ = writeln!(
        report,
        "Arquitetura: {} ({})",
        env::consts::ARCH,
        env::consts::OS
    );
    let _ = writeln!(
        report,
        "Kernel: {}",
        first_meaningful_line(fs::read_to_string("/proc/sys/kernel/osrelease").ok())
    );
    let _ = writeln!(
        report,
        "Distribuição:\n{}",
        first_meaningful_line(fs::read_to_string("/etc/os-release").ok())
    );
    let _ = writeln!(
        report,
        "Libc: {}",
        first_meaningful_line(probe_command("getconf", &["GNU_LIBC_VERSION"]))
    );
    if let Ok(memory) = fs::read_to_string("/proc/meminfo") {
        if let Some(line) = memory.lines().find(|line| line.starts_with("MemTotal:")) {
            let _ = writeln!(report, "Memória física: {line}");
        }
    }

    let session = env::var("XDG_SESSION_TYPE").unwrap_or_else(|_| "não definida".into());
    let _ = writeln!(report, "\nSessão gráfica: {session}");
    let _ = writeln!(
        report,
        "DISPLAY: {}",
        env::var("DISPLAY").unwrap_or_else(|_| "não definido".into())
    );
    let _ = writeln!(
        report,
        "WAYLAND_DISPLAY: {}",
        env::var("WAYLAND_DISPLAY").unwrap_or_else(|_| "não definido".into())
    );
    let _ = writeln!(
        report,
        "DBUS_SESSION_BUS_ADDRESS: {}",
        if env::var_os("DBUS_SESSION_BUS_ADDRESS").is_some() {
            "definido"
        } else {
            "não definido"
        }
    );
    let _ = writeln!(
        report,
        "XDG Desktop Portal: {}",
        which("xdg-desktop-portal").map_or("comando não encontrado".into(), |path| path
            .display()
            .to_string())
    );
    let _ = writeln!(
        report,
        "Portal GTK: {}",
        which("xdg-desktop-portal-gtk").map_or(
            "não encontrado no PATH (pode estar em outra pasta do sistema)".into(),
            |path| path.display().to_string()
        )
    );
    let _ = writeln!(
        report,
        "Portal KDE: {}",
        which("xdg-desktop-portal-kde").map_or(
            "não encontrado no PATH (pode estar em outra pasta do sistema)".into(),
            |path| path.display().to_string()
        )
    );
    let _ = writeln!(
        report,
        "Zenity (fallback dos diálogos): {}",
        which("zenity").map_or("não encontrado".into(), |path| path.display().to_string())
    );

    let kernel = fs::read_to_string("/proc/sys/kernel/osrelease").unwrap_or_default();
    let version = kernel
        .split(['.', '-', '+'])
        .take(2)
        .map(|part| part.parse::<u32>().unwrap_or(0))
        .collect::<Vec<_>>();
    let ntsync_kernel_recommended =
        version.len() == 2 && (version[0] > 6 || (version[0] == 6 && version[1] >= 14));
    let _ = writeln!(
        report,
        "NTSync: {} (recomendação Vinegar: kernel 6.14+; dispositivo /dev/ntsync {})",
        if Path::new("/dev/ntsync").exists() {
            "dispositivo presente"
        } else {
            "dispositivo não encontrado"
        },
        if ntsync_kernel_recommended {
            "esperado/recomendado para esta versão do kernel"
        } else {
            "não indicado pela versão do kernel"
        }
    );

    let _ = writeln!(report, "\nGráficos");
    let _ = writeln!(
        report,
        "Vulkan: {}",
        first_meaningful_line(probe_command("vulkaninfo", &["--summary"]))
    );
    if env::var_os("DISPLAY").is_some() {
        let _ = writeln!(
            report,
            "OpenGL/GLX: {}",
            first_meaningful_line(probe_command("glxinfo", &["-B"]))
        );
    } else {
        let _ = writeln!(
            report,
            "OpenGL/GLX: DISPLAY não está definido; instale mesa-utils e execute numa sessão X11/XWayland para consultar."
        );
    }

    let _ = writeln!(report, "\nVinegar / Roblox Studio");
    let flatpak = flatpak_vinegar_available();
    let _ = writeln!(
        report,
        "Flatpak Vinegar oficial: {}",
        flatpak.map_or("não detectado".into(), |path| format!(
            "detectado ({})",
            path.display()
        ))
    );
    let _ = writeln!(report, "Comandos Vinegar:\n{}", describe_launchers());
    let prefix = explicit_prefix
        .map(Path::to_path_buf)
        .or_else(detect_prefix);
    if let Some(prefix) = prefix {
        let canonical = prefix.canonicalize().unwrap_or(prefix.clone());
        let _ = writeln!(report, "Prefixo usado: {}", canonical.display());
        let _ = writeln!(
            report,
            "drive_c: {}",
            if canonical.join("drive_c").is_dir() {
                "presente"
            } else {
                "ausente"
            }
        );
        match locate_studio(&canonical) {
            Ok((exe, version_dir)) => {
                let _ = writeln!(report, "RobloxStudioBeta.exe: {}", exe.display());
                let _ = writeln!(
                    report,
                    "Versão do Studio: {}",
                    version_dir
                        .file_name()
                        .unwrap_or_default()
                        .to_string_lossy()
                );
                let _ = writeln!(
                    report,
                    "Executável: tamanho {} bytes; {}",
                    fs::metadata(&exe).map(|m| m.len()).unwrap_or(0),
                    readonly_status(&exe)
                );
                let _ = writeln!(
                    report,
                    "SHA-256 do Studio: {}",
                    sha256_file(&exe).unwrap_or_else(|_| "não calculado".into())
                );
                let themes = canonical.join("drive_c/Platfor/Base/QtUI/themes");
                let _ = writeln!(
                    report,
                    "Pasta Foundation: {} ({})",
                    themes.display(),
                    if themes.exists() {
                        readonly_status(&themes)
                    } else {
                        "ainda não criada"
                    }
                );
            }
            Err(problem) => {
                let _ = writeln!(report, "Roblox Studio: {problem}");
            }
        }
    } else {
        let _ = writeln!(
            report,
            "Prefixo Vinegar: não detectado. Abra o Vinegar uma vez ou informe --prefix."
        );
    }
    let _ = writeln!(
        report,
        "Studio em execução: {}",
        if running_studio() {
            "sim (feche antes de aplicar/restaurar)"
        } else {
            "não detectado"
        }
    );

    let japanese_font = probe_command("fc-match", &["-f", "%{file}", "sans:lang=ja"]);
    let japanese_font = japanese_font.filter(|path| !path.trim().is_empty());
    let _ = writeln!(report, "\nFontes");
    let _ = writeln!(
        report,
        "Fonte japonesa preferida pelo Fontconfig: {}",
        japanese_font.unwrap_or_else(|| "não encontrada (instale Noto CJK ou IPA Gothic)".into())
    );
    let _ = writeln!(
        report,
        "Ferramentas de diagnóstico: vulkaninfo {}, glxinfo {}, fc-match {}",
        if which("vulkaninfo").is_some() {
            "presente"
        } else {
            "ausente"
        },
        if which("glxinfo").is_some() {
            "presente"
        } else {
            "ausente"
        },
        if which("fc-match").is_some() {
            "presente"
        } else {
            "ausente"
        }
    );

    let _ = writeln!(
        report,
        "\nO diagnóstico é somente leitura: não instala pacotes, não altera o prefixo Wine e não modifica configurações do sistema."
    );
    report
}

#[cfg(not(target_os = "linux"))]
pub fn diagnostics_report(_explicit_prefix: Option<&Path>) -> String {
    "O diagnóstico de compatibilidade Linux só está disponível no binário Linux do NiceStudio."
        .into()
}
