#!/usr/bin/env sh
set -eu
SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
MANIFEST="$SCRIPT_DIR/rust-launcher/Cargo.toml"
TARGET="${1:-x86_64-unknown-linux-gnu}"

command -v cargo >/dev/null 2>&1 || { echo "Rust/Cargo is required." >&2; exit 1; }
command -v rustc >/dev/null 2>&1 || { echo "rustc is required." >&2; exit 1; }

echo "Checking Rust formatting..."
cargo fmt --manifest-path "$MANIFEST" -- --check

echo "Running Rust unit tests..."
cargo test --locked --manifest-path "$MANIFEST"

echo "Building NiceStudio for $TARGET..."
cargo build --release --locked --target "$TARGET" --manifest-path "$MANIFEST"

BINARY="$SCRIPT_DIR/rust-launcher/target/$TARGET/release/NiceStudio"
test -x "$BINARY" || { echo "Build did not produce an executable: $BINARY" >&2; exit 1; }

if command -v ldd >/dev/null 2>&1 && ! echo "$TARGET" | grep -q 'musl'; then
    if ldd "$BINARY" 2>&1 | grep -q 'not found'; then
        echo "The binary has unresolved shared-library dependencies." >&2
        ldd "$BINARY" >&2
        exit 1
    fi
fi

echo "Build successful: $BINARY"
echo "Run: $BINARY --diagnostics"
