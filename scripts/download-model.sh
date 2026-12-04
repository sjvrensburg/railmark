#!/usr/bin/env bash
# download-model.sh — Fetch the ONNX layout model that release builds bundle.
#
# Usage:
#   ./scripts/download-model.sh [output-dir]
#
# Writes PP-DocLayoutV4-int8.onnx into <output-dir> (default: ./models) and verifies
# its SHA-256. Re-running is cheap: an existing file with the right digest is
# left alone.
#
# Release artifacts bundle this model so that `--export` gets layout analysis
# out of the box; without it, export falls back to plain text.

set -euo pipefail

# The V4 INT8 build (v2: its geometry head is not quantized, so --rectify works).
# Served under a versioned name, saved under the name RailReader.Core probes.
MODEL_NAME="PP-DocLayoutV4-int8.onnx"
MODEL_URL="https://huggingface.co/stefanj0/PP-DocLayoutV4-int8-onnx/resolve/main/PP-DocLayoutV4-int8-v2.onnx"
# Pinned so a silently-changed upstream file fails the build instead of
# shipping unnoticed inside a release.
MODEL_SHA256="1fb0d383267d168e4ce2d7970ad56264517d5538d149d24440f27cdbe01bd186"

OUTPUT_DIR="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/models}"
OUTPUT_PATH="${OUTPUT_DIR}/${MODEL_NAME}"

verify() {
    local actual
    actual="$(sha256sum "$1" | cut -d' ' -f1)"
    [[ "$actual" == "$MODEL_SHA256" ]]
}

mkdir -p "$OUTPUT_DIR"

if [[ -f "$OUTPUT_PATH" ]] && verify "$OUTPUT_PATH"; then
    echo "Model already present and verified: ${OUTPUT_PATH}"
    exit 0
fi

echo "Downloading ${MODEL_NAME} (~64 MB)..."
curl -fL --retry 3 --retry-delay 5 -o "${OUTPUT_PATH}.tmp" "$MODEL_URL"

if ! verify "${OUTPUT_PATH}.tmp"; then
    echo "Error: SHA-256 mismatch for ${MODEL_NAME}." >&2
    echo "  expected: ${MODEL_SHA256}" >&2
    echo "  actual:   $(sha256sum "${OUTPUT_PATH}.tmp" | cut -d' ' -f1)" >&2
    rm -f "${OUTPUT_PATH}.tmp"
    exit 1
fi

mv "${OUTPUT_PATH}.tmp" "$OUTPUT_PATH"
echo "Verified: ${OUTPUT_PATH}"
