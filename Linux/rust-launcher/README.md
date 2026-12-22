# NiceStudio Linux launcher (Rust)

This is the native Linux entry point for the NiceStudio/Vinegar companion.

- Target: x86_64-unknown-linux-musl (static; no dynamic glibc dependency).
- Output: ../NiceStudio (ELF 64-bit, statically linked).
- The Python companion source is embedded at compile time from ../nicestudio_vinegar.py.
- At runtime the executable extracts the embedded script to $XDG_CACHE_HOME/nicestudio-vinegar/embedded/ (or ~/.cache/...).
- Before opening the GUI, the launcher checks whether the selected Python can import Tkinter.
- If Tkinter is missing, it requests administrator authorization through pkexec (preferred) or sudo, then installs the matching package through apt, dnf, pacman, zypper, or apk. It never bypasses system authorization.
- CLI commands such as --help, --detect-vinegar, --apply, and --cpu-cap do not require Tkinter.
- The companion GUI offers Portuguese and Japanese (日本語) and remembers the selected language.
- The launcher is portable across glibc-based distributions because it uses static musl; Python 3, Tkinter, Tcl/Tk and the graphical session remain system dependencies.

## Run on Linux

```sh
chmod +x ../NiceStudio
../NiceStudio
```

If automatic installation is unavailable, install the Tkinter package for your distribution and run the launcher again. Python 3 itself is still required.

## Build on Linux

Install Rust, the musl target and the musl linker tools:

```sh
sudo apt-get install musl-tools
rustup target add x86_64-unknown-linux-musl
cargo build --release --target x86_64-unknown-linux-musl
cp target/x86_64-unknown-linux-musl/release/NiceStudio ../NiceStudio
chmod +x ../NiceStudio
```

## Cross-build from Windows

The repository workflow builds and tests the static Linux binary on Ubuntu using GitHub Actions. The main Windows C# WinForms interface has not been ported to Linux. This launcher opens the existing Linux/Vinegar companion and does not claim full WinForms parity.
