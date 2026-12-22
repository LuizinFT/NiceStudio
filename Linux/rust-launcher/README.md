# NiceStudio Linux (Rust)

This crate builds the native Linux application. Both the graphical interface and the Vinegar integration are implemented in Rust; there is no Python/Tkinter runtime dependency.

## Targets and rendering

- Release target: `x86_64-unknown-linux-gnu`, built on Ubuntu 22.04 for a conservative glibc baseline.
- Additional portability check: `x86_64-unknown-linux-musl` (Cargo type-check in CI; this is not a released musl binary).
- Window backends: X11/XWayland and Wayland through eframe/winit.
- Renderer: OpenGL through eframe's Glow backend. Vulkan is inspected by diagnostics but is not forced by NiceStudio.
- Native file dialogs use the XDG Desktop Portal backend in rfd, with a desktop-supported fallback such as Zenity.
- Settings use XDG config/state directories.

## Features

- Import exported Foundation dark/light themes and script editor color metadata.
- Validate the Roblox Studio executable's expected markers and SHA-256 before applying or restoring.
- Replace executable bytes through a temporary copy and atomic rename.
- Back up and restore supported TTF/OTF fonts and QFont settings, with path traversal and SHA-256 validation.
- Launch Roblox Studio through the official Vinegar Flatpak or a user-configured command.
- Read-only Linux diagnostics through `--diagnostics`.
- Optional experimental CPU monitor. It is disabled by default because it uses short SIGSTOP/SIGCONT pauses and can cause stutter.

## Build on Linux

On Ubuntu 22.04 or later, install native build dependencies:

```sh
sudo apt-get install build-essential pkg-config libx11-dev libxkbcommon-dev libwayland-dev libegl1-mesa-dev libgl1-mesa-dev
```

Then from the repository root:

```sh
./Linux/build-linux.sh
```

To build directly from this crate:

```sh
cargo fmt -- --check
cargo test --locked
cargo build --release --locked --target x86_64-unknown-linux-gnu
```

## Run

```sh
./target/x86_64-unknown-linux-gnu/release/NiceStudio --diagnostics
./target/x86_64-unknown-linux-gnu/release/NiceStudio
```

The Roblox Studio runtime remains under Vinegar's control. NiceStudio does not install or replace Wine, DXVK, Vulkan drivers or system packages automatically.

The main Windows application remains a separate C# WinForms build; this crate is the native Rust Linux application and does not imply complete feature parity with the Windows interface.
