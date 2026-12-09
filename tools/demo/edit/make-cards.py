#!/usr/bin/env python3
"""Title and end cards for the films, in the website's look (docs/index.html: white paper, black ink,
Atkinson Hyperlegible Next and Mono, and a highlighter-yellow mark swept across a phrase), as short
videos.

    make-cards.py [OUT_DIR [CARD ...]]   # default tools/demo/out/edit/cards; needs google-chrome,
                                         # ffmpeg, ImageMagick and tools/demo/fonts (setup-fonts.sh)

Adapted from RailReader2's make-cards.py. Chrome draws each layer on a transparent page (the brand,
the mark's yellow, the headline's text, the footer); ffmpeg lets the brand, headline and footer rise
in one after another, then sweeps the yellow in behind the marked phrase left to right, as the site's
hero does. cards.json gives each card's words and length. The cards carry a silent audio track so they
join a film's timeline like any clip.
"""
import json, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.abspath(os.path.join(HERE, "..", "fonts"))
OUT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 and sys.argv[1] else os.path.join(HERE, "..", "out", "edit", "cards"))
os.makedirs(OUT, exist_ok=True)
PAPER, INK, SOFT, YELLOW = "#ffffff", "#000000", "#4a4a4a", "#ffff00"
LAYERS = ["brand", "mark", "headline", "footer"]

PAGE = """<!doctype html><meta charset="utf-8"><style>
html, body {{ margin: 0; width: 1920px; height: 1080px; background: transparent; overflow: hidden; }}
body {{ box-sizing: border-box; padding: 130px 150px; display: flex; flex-direction: column; color: {ink};
       font-family: 'Atkinson Hyperlegible Next', sans-serif; }}
.layer {{ visibility: hidden; }}
.brand {{ display: flex; align-items: baseline; gap: 22px; font-weight: 700; font-size: 60px; letter-spacing: -0.01em; }}
.brand .rule {{ flex: 1; border-bottom: 2px solid #d4d4d4; transform: translateY(-14px); }}
.headline {{ font-weight: 700; font-size: {size}px; line-height: 1.08; letter-spacing: -0.02em; margin: auto 0; max-width: 1580px; }}
.headline mark {{ background: transparent; color: inherit; padding: 0 0.08em; margin: 0 -0.08em; }}
.footer {{ font-size: 34px; color: {soft}; }} .footer b {{ font-weight: 400; padding: 0 0.2em; }}
.footer .url {{ font-family: 'Atkinson Hyperlegible Mono', monospace; color: {ink}; }}
/* the layer being drawn */
body[data-show=brand] .brand, body[data-show=footer] .footer, body[data-show=headline] .headline,
body[data-show=mark] .headline {{ visibility: visible; }}
body[data-show=mark] .headline {{ color: transparent; }} body[data-show=mark] .headline mark {{ background: {yellow}; }}
</style>
<body data-show="{show}">
<div class="layer brand">RailMark<span class="rule"></span></div>
<div class="layer headline">{headline}</div>
<div class="layer footer">{footer}</div>
</body>"""


def run(*a, env=None):
    subprocess.run(a, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, env=env)


# Chrome finds the fonts as installed fonts, through a fontconfig data folder of their own: a web
# font can still be loading when a headless screenshot is taken, and the mark layer and the text
# layer must be laid out alike.
DATA = os.path.join(OUT, ".data")
os.makedirs(os.path.join(DATA, "fonts"), exist_ok=True)
for f in os.listdir(FONTS):
    if f.endswith(".ttf") and not os.path.exists(os.path.join(DATA, "fonts", f)):
        os.symlink(os.path.join(FONTS, f), os.path.join(DATA, "fonts", f))
CHROME_ENV = dict(os.environ, XDG_DATA_HOME=DATA, HOME=DATA)


def bbox(png):
    """x, y, w, h of the opaque pixels."""
    w, h, x, y = subprocess.check_output(["magick", png, "-alpha", "extract", "-threshold", "50%", "-format",
                                          "%@", "info:"]).decode().replace("+", "x").split("x")
    return int(x), int(y), int(w), int(h)


only = set(sys.argv[2:])
for name, card in json.load(open(os.path.join(HERE, "cards.json"))).items():
    if only and name not in only:
        continue
    png = {}
    for layer in LAYERS:
        page, png[layer] = os.path.join(OUT, f"{name}.{layer}.html"), os.path.join(OUT, f"{name}.{layer}.png")
        open(page, "w").write(PAGE.format(fonts=FONTS, show=layer, ink=INK, soft=SOFT, yellow=YELLOW,
                                          size=card.get("size", 140), headline=card["headline"], footer=card["footer"]))
        run("google-chrome", "--headless=new", "--disable-gpu", "--hide-scrollbars", "--window-size=1920,1080",
            "--default-background-color=00000000", "--allow-file-access-from-files", "--virtual-time-budget=3000", f"--screenshot={png[layer]}", "file://" + page, env=CHROME_ENV)
        os.remove(page)
    d = card["seconds"]
    mx, my, mw, mh = bbox(png["mark"])
    sweep = 0.15 + 0.3 * 1 + 0.75   # once the headline has settled
    inputs = ["-f", "lavfi", "-t", str(d), "-i", f"color=c={PAPER}:s=1920x1080:r=60"]
    for layer in LAYERS:
        inputs += ["-loop", "1", "-t", str(d), "-i", png[layer]]
    inputs += ["-f", "lavfi", "-t", str(d), "-i", f"color=c={PAPER}:s={mw + 4}x{mh + 4}:r=60",
               "-f", "lavfi", "-t", str(d), "-i", "anullsrc=r=48000:cl=stereo"]
    rise = lambda i, start: (f"[{i}:v]format=rgba,fade=in:st={start}:d=0.5:alpha=1[l{i}]",
                             f"overlay=x=0:y='30*pow(1-min(1\\,max(0\\,(t-{start})/0.6))\\,3)'")
    chain, last = [], "[0:v]"
    # brand (1), then the mark (2) under a paper-coloured cover sliding off it, then the headline (3), footer (4)
    f, o = rise(1, 0.15); chain += [f, f"{last}[l1]{o}[o1]"]; last = "[o1]"
    chain.append(f"{last}[2:v]overlay=0:0[o2]"); last = "[o2]"
    chain.append(f"{last}[5:v]overlay=x='{mx - 2}+({mw + 4})*min(1\\,max(0\\,(t-{sweep})/0.45))':y={my - 2}[o5]"); last = "[o5]"
    f, o = rise(3, 0.45); chain += [f, f"{last}[l3]{o}[o3]"]; last = "[o3]"
    f, o = rise(4, 0.75); chain += [f, f"{last}[l4]{o}[o4]"]; last = "[o4]"
    run("ffmpeg", "-y", *inputs, "-filter_complex", ";".join(chain), "-map", last, "-map", "6:a",
        "-c:v", "libx264", "-crf", "12", "-pix_fmt", "yuv420p", "-c:a", "aac", "-shortest", os.path.join(OUT, name + ".mp4"))
    if not os.environ.get("RM_DEMO_KEEP_LAYERS"):
        for p in png.values():
            os.remove(p)
    print(name, d)
