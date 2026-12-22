# NiceStudio Linux launcher (Rust)

This is the native Linux entry point for the NiceStudio/Vinegar companion.

- Target: `x86_64-unknown-linux-musl`
- Output: `../NiceStudio` (ELF 64-bit)
- The Python companion source is embedded at compile time from `../nicestudio_vinegar.py`.
- At runtime the executable extracts the embedded script to `$XDG_CACHE_HOME/nicestudio-vinegar/embedded/` (or `~/.cache/...`) and starts Python 3.
- Before opening the GUI, the launcher checks whether the selected Python can import Tkinter.
- If Tkinter is missing, it requests administrator authorization through `pkexec` (preferred) or `sudo`, then installs the matching package through apt, dnf, pacman, zypper, or apk. It never bypasses system authorization.
- CLI commands such as `--help`, `--detect-vinegar`, `--apply`, and `--cpu-cap` do not require Tkinter.
- The companion GUI offers Portuguese and Japanese (`日本語`) and remembers the selected language.

## Run on Linux

```sh
chmod +x ../NiceStudio
../NiceStudio
```

If automatic installation is unavailable, install the Tkinter package for your distribution and run the launcher again. Python 3 itself is still required.

## Build on Linux

Install Rust and its musl target:

```sh
rustup target add x86_64-unknown-linux-musl
cargo build --release --target x86_64-unknown-linux-musl
cp target/x86_64-unknown-linux-musl/release/NiceStudio ../NiceStudio
chmod +x ../NiceStudio
```

## Cross-build from Windows

The repository is built from Windows using the Rust MSVC toolchain and its bundled LLD linker:

```powershell
rustup target add x86_64-unknown-linux-musl
$sysroot = (rustc --print sysroot).Trim()
$env:CARGO_TARGET_X86_64_UNKNOWN_LINUX_MUSL_LINKER = Join-Path $sysroot "lib/rustlib/x86_64-pc-windows-msvc/bin/rust-lld.exe"
$env:RUSTFLAGS = "-C target-feature=+crt-static"
cargo build --release --target x86_64-unknown-linux-musl
Copy-Item target/x86_64-unknown-linux-musl/release/NiceStudio ../NiceStudio -Force
```

The main C# WinForms interface has not been ported to Linux. This launcher opens the existing Linux/Vinegar companion and does not claim full WinForms parity.
