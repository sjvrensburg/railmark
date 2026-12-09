#!/usr/bin/env python3
"""Lay the voice-over (make-vo.py) onto an exported film.

    mix-vo.py FILM ...       # e.g. rail; writes out/edit/<film>-vo.mp4 beside the silent film

Each line starts at a second of the film (title card included), placed against what the line is about:
a line names an action just before or as it happens on screen. The build stops if two lines overlap or
the last one runs past the end. The picture is copied as it is; the voice is the only sound.
"""
import json, os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
EDIT = os.path.abspath(os.path.join(HERE, "..", "out", "edit"))
VO = os.path.join(EDIT, "vo")
GAP = 0.25   # the least silence between two lines

# (line, start) in film seconds.  review.mp4: title 0-3.8; take 1.3-18.6 -> 3.8-21.1 (take + 2.5);
# take 24.0-50.8 -> 21.1-47.9 (take - 2.9); end card from 47.9.
LINES = {
    "review": [("review-1", 0.3),    # the title card
               ("review-2", 5.0),    # bat review.json (take 1.5-2.0)
               ("review-3", 12.6),   # the apply command, typed take 10.7-11.2, its output
               ("review-4", 18.1),   # railreader2 paper-marked.pdf (take 15.8), the app at take ~17
               ("review-5", 23.4),   # the zoom (take 26.5)
               ("review-6", 28.0),   # View > Comments (take 31.0-33.8)
               ("review-7", 36.6),   # the list scrolled (take 41.2, 44.4)
               ("review-8", 48.4)],  # the end card
    # notes.mp4: title 0-3.6; take 1.3-39.2 -> 3.6-41.5 (take + 2.3); end card from 41.5.
    "notes": [("notes-1", 0.4),      # the title card
              ("notes-2", 3.8),      # railmark paper.pdf -o notes.md (take 1.8)
              ("notes-3", 7.8),      # bat notes.md (take 5.2)
              ("notes-4", 13.0),     # the second page (take 10.3)
              ("notes-5", 19.2),     # --format json (take 17.7)
              ("notes-6", 27.6),     # --export (take 25.7)
              ("notes-7", 34.8),     # the headings (take 32.3)
              ("notes-8", 41.9)],    # the end card
    # word.mp4: title 0-3.8; take 0.5-17.8 -> 3.8-21.1 (take + 3.3); take 23.6-50.4 -> 21.1-47.9
    # (take - 2.5); end card from 47.9.
    "word": [("word-1", 0.3),        # the title card
             ("word-2", 5.0),        # LibreOffice, the review in the margin
             ("word-3", 10.2),       # LibreOffice closed (take 6.6), the command typed (take 9.9)
             ("word-4", 14.2),       # its output; the PDF opens (take 15.5)
             ("word-5", 22.6),       # the zoom (take 26.1)
             ("word-6", 28.9),       # the Comments pane (take 30.7-33.5)
             ("word-7", 38.6),       # the thread scrolled into view (take 40.8, 44.0)
             ("word-8", 48.3)],      # the end card
    # reel.mp4 (make-reel.py): title 0-4.4, then the segments from 4.0, 10.0, 15.9, 20.5 (review),
    # 26.6, 31.9 (notes), 37.2, 42.5, 49.1, 54.0 (word), end card from 60.1.
    "reel": [("reel-1", 0.3),      # the title card
             ("reel-2", 5.0),      # the plan
             ("reel-3", 10.6),     # the apply command
             ("reel-4", 16.0),     # the marked abstract, then the list
             ("reel-5", 26.8),     # the notes as Markdown
             ("reel-6", 31.1),     # JSON
             ("reel-7", 37.5),     # the Word document
             ("reel-8", 42.7),     # railmark --from-docx
             ("reel-10", 49.3),    # the PDF review, every change in its place
             ("reel-9", 54.2),     # the threads
             ("reel-11", 60.4)],   # the end card
}


def duration(path):
    return float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                                          "-of", "csv=p=0", path]).decode())


def mix(film):
    src, out = os.path.join(EDIT, f"{film}.mp4"), os.path.join(EDIT, f"{film}-vo.mp4")
    seconds = json.load(open(os.path.join(VO, "vo.json")))["lines"]
    total, end = duration(src), 0.0
    args, parts = [], []
    for i, (name, start) in enumerate(LINES[film]):
        length = seconds[name]["seconds"]
        if start < end + GAP:
            sys.exit(f"{film}: {name} at {start} s starts before the line before it ends ({end:.2f} s)")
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


for film in sys.argv[1:] or [f for f in LINES if LINES[f]]:
    mix(film)
