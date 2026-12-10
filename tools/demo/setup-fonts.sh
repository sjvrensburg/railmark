#!/bin/bash
# The website's fonts (docs/index.html: Atkinson Hyperlegible Next and Mono, Source Serif 4, all
# under the SIL Open Font License), as TTF files in tools/demo/fonts/ (untracked): the cards are drawn
# with them, and the take's terminal is set in the Mono.
set -eu
HERE=$(cd "$(dirname "$0")" && pwd); OUT=$HERE/fonts; mkdir -p "$OUT"
CSS='https://fonts.googleapis.com/css2?family=Atkinson+Hyperlegible+Mono:wght@400;700&family=Atkinson+Hyperlegible+Next:ital,wght@0,400;0,700;1,400&family=Source+Serif+4:ital,opsz,wght@0,8..60,400;0,8..60,600;1,8..60,400'
curl -fsSL -A curl "$CSS" | python3 -I -c '
import re, sys
css = sys.stdin.read()
for block in re.findall(r"@font-face \{(.*?)\}", css, re.S):
    fam = re.search(r"font-family: .(.*?).;", block).group(1).replace(" ", "")
    style = re.search(r"font-style: (\w+)", block).group(1)
    weight = re.search(r"font-weight: (\d+)", block).group(1)
    url = re.search(r"url\((.*?)\)", block).group(1)
    print(url, fam + "-" + weight + ("-italic" if style == "italic" else "") + ".ttf")
' | while read -r url name; do curl -fsSL -o "$OUT/$name" "$url"; done
ls "$OUT"
