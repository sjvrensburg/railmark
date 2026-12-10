#!/usr/bin/env python3
"""The feature reel: the best moments of the three films (review, notes, word), crossfaded, between the reel's own title
and end cards.

    make-reel.py [OUT]      # default tools/demo/out/edit/reel.mp4; needs ffmpeg and ImageMagick

Run after build-films.py and make-cards.py. The segments are cut from the exported films, so their
captions, cursor and zooms come along; each is given as two anchors of its film's take (timeline.py),
so it stays on its action when a film is rebuilt from a new take. The reel cards are full-frame like
every card; they are set into the films' frame (mist wallpaper, padding, rounded corners, shadow) by
laying them over a frame of a film's own title card, so the reel opens and closes in the same frame as
the footage. Writes reel.json (where each segment lands) for mix-vo.py.
"""
import json, os, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from timeline import EDIT, INNER_X, INNER_Y, INNER_W, INNER_H, RADIUS, Film

OUT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(EDIT, "reel.mp4"))
FADE = 0.4

# (film, from, to), anchors of the film's take; each starts with its caption on screen.
SEGMENTS = [
    ("review", "plan+0.3", "apply-0.7"),        # the agent's plan
    ("review", "apply", "open-0.4"),            # railmark writes it into the PDF
    ("review", "zoom+0.1", "pane-0.5"),         # the marked abstract
    ("review", "widen+0.9", "list+3.2"),        # each remark listed, with its author
    ("notes", "read+0.15", "key:space"),        # the notes as Markdown
    ("notes", "json", "json+5.7"),              # or JSON
    ("word", 0.6, "close-0.3"),                 # a Word review
    ("word", "close+0.1", "convert+5.1"),       # railmark --from-docx
    ("word", "zoom+0.05", "pane-0.25"),         # every change in its place
    ("word", "list+0.4", "list+7.0"),           # replies threaded, resolved stays resolved (the second scroll)
]


def run(*cmd):
    subprocess.run(cmd, check=True)


def framed_card(name, tmp):
    """A reel card set into the films' frame."""
    plate, mask = os.path.join(tmp, "plate.png"), os.path.join(tmp, "mask.png")
    if not os.path.exists(plate):
        run("ffmpeg", "-v", "error", "-y", "-ss", "2", "-i", os.path.join(EDIT, "review.mp4"),
            "-frames:v", "1", plate)
        run("magick", "-size", f"{INNER_W}x{INNER_H}", "xc:black", "-fill", "white", "-draw",
            f"roundrectangle 0,0 {INNER_W - 1},{INNER_H - 1} {RADIUS},{RADIUS}", mask)
    out = os.path.join(tmp, f"{name}.mp4")
    run("ffmpeg", "-v", "error", "-y", "-loop", "1", "-i", plate,
        "-i", os.path.join(EDIT, "cards", f"{name}.mp4"), "-loop", "1", "-i", mask,
        "-filter_complex",
        f"[1:v]scale={INNER_W}:{INNER_H}:flags=lanczos,format=rgba[c];[2:v]format=gray[m];"
        f"[c][m]alphamerge[cm];[0:v][cm]overlay={INNER_X}:{INNER_Y}:shortest=1,fps=60,format=yuv420p[v]",
        "-map", "[v]", "-map", "1:a", "-c:v", "libx264", "-crf", "16", "-preset", "slow",
        "-c:a", "aac", "-shortest", out)
    return out


def duration(path):
    return float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                                          "-of", "csv=p=0", path]).decode())


def main():
    films = {name: Film(name) for name in {s[0] for s in SEGMENTS}}
    edge = lambda film, anchor: films[film].from_take(films[film].take.at(anchor), anchor)
    segments = [(film, edge(film, a), edge(film, b)) for film, a, b in SEGMENTS]
    with tempfile.TemporaryDirectory() as tmp:
        clips = [(framed_card("reel-title", tmp), None, None)]
        clips += [(os.path.join(EDIT, f"{film}.mp4"), a, b) for film, a, b in segments]
        clips.append((framed_card("reel-end", tmp), None, None))
        args, parts, lengths = [], [], []
        for i, (path, a, b) in enumerate(clips):
            if a is None:
                args += ["-i", path]
                lengths.append(duration(path))
            else:
                args += ["-ss", f"{a}", "-t", f"{b - a}", "-i", path]
                lengths.append(b - a)
            parts.append(f"[{i}:v]fps=60,format=yuv420p,setpts=PTS-STARTPTS,settb=1/60000[v{i}]")
        chain, prev, t, starts = [], "v0", 0.0, [0.0]
        for i in range(1, len(clips)):
            t += lengths[i - 1] - FADE
            starts.append(round(t, 3))
            chain.append(f"[{prev}][v{i}]xfade=transition=fade:duration={FADE}:offset={t:.3f}[x{i}]")
            prev = f"x{i}"
        total = sum(lengths) - FADE * (len(clips) - 1)
        graph = ";".join(parts + chain) + f";anullsrc=r=48000:cl=stereo,atrim=0:{total:.3f}[a]"
        run("ffmpeg", "-v", "error", "-y", *args, "-filter_complex", graph, "-map", f"[{prev}]",
            "-map", "[a]", "-c:v", "libx264", "-crf", "18", "-preset", "slow", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-movflags", "+faststart", OUT)
        json.dump(dict(film=OUT, seconds=round(total, 3), end_at=starts[-1],
                       segments=[dict(film=film, **{"from": a, "to": b, "at": s})
                                 for (film, a, b), s in zip(segments, starts[1:-1])]),
                  open(os.path.join(EDIT, "reel.json"), "w"), indent=1)
        print(f"{OUT}: {total:.1f} s")


if __name__ == "__main__":
    main()
