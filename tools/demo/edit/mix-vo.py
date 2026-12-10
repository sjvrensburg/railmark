#!/usr/bin/env python3
"""Lay the voice-over (make-vo.py) onto an exported film.

    mix-vo.py FILM ...       # e.g. review; writes out/edit/<film>-vo.mp4 beside the silent film
                             # RM_DEMO_VO_DIR=vo-maeve reads that folder and writes <film>-vo-maeve.mp4

Each line starts at an anchor of the film (timeline.py): `title+0.3` and `end+0.4` count from the film's
first frame and from its end card, anything else is a moment of the take (`apply+1.5`, `key:space`),
so a line names an action just before or as it happens on screen, and stays with it when the take is
recorded again or the film is cut differently. In the reel an anchor names its film first
(`review:zoom+0.2`). The build stops if two lines overlap or the last one runs past the end; another
voice speaks at another pace, so RM_DEMO_VO_SLIP (seconds, default 0) lets a line start that much later
than written when the line before it is still being spoken. The picture is copied as it is; the voice
is the only sound. Ported from RailReader2's mix-vo.py.
"""
import json, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from timeline import EDIT, Film

VO_DIR = os.environ.get("RM_DEMO_VO_DIR", "vo")
VO = os.path.join(EDIT, VO_DIR)
GAP = 0.25   # the least silence between two lines
SLIP = float(os.environ.get("RM_DEMO_VO_SLIP", "0"))   # how far a line may start after its written time

LINES = {
    "review": [("review-1", "title+0.3"),    # the title card
               ("review-2", "plan+1.3"),     # bat review.json
               ("review-3", "apply+1.5"),    # the apply command typed, then its output
               ("review-4", "open+0.3"),     # railreader2 paper-marked.pdf; the app opens
               ("review-5", "zoom+2.3"),     # the zoom
               ("review-6", "pane+1.3"),     # View > Side Panel > Comments
               ("review-7", "list+0.3"),     # the list scrolled
               ("review-8", "end+0.5")],     # the end card
    "notes": [("notes-1", "title+0.4"),      # the title card
              ("notes-2", "extract+0.3"),    # railmark paper.pdf -o notes.md
              ("notes-3", "read+1.0"),       # bat notes.md
              ("notes-4", "key:space+0.7"),  # the second page
              ("notes-5", "json+0.9"),       # --format json
              ("notes-6", "export+1.05"),    # --export
              ("notes-7", "key:ctrl+l:3+1.7"),  # the headings
              ("notes-8", "end+0.4")],       # the end card
    "word": [("word-1", "title+0.3"),        # the title card
             ("word-2", "1.7"),              # LibreOffice, the review in the margin
             ("word-3", "close+0.3"),        # LibreOffice closed, the command typed
             ("word-4", "convert+2.3"),      # its output; the PDF opens
             ("word-5", "zoom+1.45"),        # the zoom
             ("word-6", "pane+2.15"),        # the Comments pane
             ("word-7", "list+2.3"),         # the thread scrolled into view
             ("word-8", "end+0.4")],         # the end card
    # reel.mp4 (make-reel.py): title, four review segments, two notes, four word, end card.
    "reel": [("reel-1", "title+0.3"),             # the title card
             ("reel-2", "review:plan+1.3"),       # the plan
             ("reel-3", "review:apply+0.6"),      # the apply command
             ("reel-4", "review:zoom+0.2"),       # the marked abstract, then the list
             ("reel-5", "notes:read+0.35"),       # the notes as Markdown
             ("reel-6", "notes:read+4.65"),       # JSON
             ("reel-7", "word:0.9"),              # the Word document
             ("reel-8", "word:close+0.3"),        # railmark --from-docx
             ("reel-10", "word:zoom+0.25"),       # the PDF review, every change in its place
             ("reel-9", "word:list+2.2"),         # the threads: the reply and the resolved comment scroll in
             ("reel-11", "end+0.3")],             # the end card
}


def duration(path):
    return float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                                          "-of", "csv=p=0", path]).decode())


def mix(film):
    src, out = os.path.join(EDIT, f"{film}.mp4"), os.path.join(EDIT, f"{film}-{VO_DIR}.mp4")
    seconds = json.load(open(os.path.join(VO, "vo.json")))["lines"]
    total, end, timeline = duration(src), 0.0, Film(film)
    args, parts = [], []
    for i, (name, anchor) in enumerate(LINES[film]):
        start, length = timeline.at(anchor), seconds[name]["seconds"]
        if start < end + GAP <= start + SLIP:
            print(f"  {name}: starts {end + GAP - start:.2f} s late")
            start = round(end + GAP, 3)
        if start < end + GAP - 1e-6:
            sys.exit(f"{film}: {name} ({anchor}) at {start} s starts before the line before it ends ({end:.2f} s)")
        end = start + length
        if end > total - 0.3:
            sys.exit(f"{film}: {name} ends at {end:.2f} s, past the film's end ({total:.2f} s)")
        print(f"  {name}: {start:5.2f}-{end:5.2f}  {seconds[name]['text']}")
        args += ["-i", os.path.join(VO, f"{name}.wav")]
        ms = int(round(start * 1000))
        parts.append(f"[{i + 1}:a]adelay={ms}|{ms}[a{i}]")
    n = len(parts)
    graph = ";".join(parts) + ";" + "".join(f"[a{i}]" for i in range(n)) + \
        f"amix=inputs={n}:normalize=0:duration=longest,apad,atrim=0:{total:.3f}[a]"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", src, *args, "-filter_complex", graph,
                    "-map", "0:v", "-map", "[a]", "-c:v", "copy", "-c:a", "aac", "-b:a", "192k",
                    "-movflags", "+faststart", out], check=True)
    print(f"{out}: {total:.1f} s")


for film in sys.argv[1:] or LINES:
    mix(film)
