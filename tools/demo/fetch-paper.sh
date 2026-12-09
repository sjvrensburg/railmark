#!/bin/bash
# "Attention Is All You Need" (Vaswani et al., 2017, arXiv:1706.03762v7), the paper the takes mark up.
# It is freely available from arXiv but is not ours to redistribute, so it is fetched into an untracked
# file and credited on screen; it is never committed. The same paper RailReader2's demo films read.
set -eu
HERE=$(cd "$(dirname "$0")" && pwd)
OUT=$HERE/docs/attention-is-all-you-need.pdf
mkdir -p "$HERE/docs"
[ -f "$OUT" ] || curl -fsSL --retry 3 -o "$OUT" "https://arxiv.org/pdf/1706.03762v7"
sha256sum "$OUT"; pdfinfo "$OUT" | grep -E "Title|Pages|Page size"
