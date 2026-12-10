#!/usr/bin/env python3
"""Builds the demo films in OpenScreen from the recorded takes, through its agent tools.

    build-films.py [review|notes|word ...]      # default: all three; output in tools/demo/out/edit/

Adapted from RailReader2's build-films.py. A film is a title card, cuts of one take and an end card
(make-cards.py), with captions on the frame. Every time below is an anchor in the take's input log
(timeline.py: `apply+1.5`, `key:ctrl+l:3`, `shown+1.6`), so a take can be recorded again without
re-timing its film; the script works out where each lands on the film. The cuts drop the seconds
while RailReader2 opens a document and nothing moves. Each film is an OpenScreen project in the
profile out/edit/os, which its editor can open, and <film>.json says where each cut lands on the film.
The feature reel is cut from these films afterwards (make-reel.py), and the voice-over laid on by
mix-vo.py.
"""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, HERE)
from osmcp import OpenScreen
from timeline import EDIT, Take

PAPER = "Paper shown: Vaswani et al., “Attention Is All You Need” (2017), arXiv:1706.03762"
MADE_UP = "The document, its study and its reviewers are made up for this demo"
# The website's look (docs/index.html): the grey desk behind white sheets; captions in ink on
# highlighter yellow, as the site marks a phrase (in Inter: OpenScreen draws only the families it
# ships). The pointer hides while it is idle, as it is through the terminal's part.
LOOK = dict(wallpaper="#ececec", aspectRatio="16:9", padding=36, borderRadius=14, shadowIntensity=0.35,
            cursor=dict(size=1.5, autoHide=True))  # the smallest size the tool takes
CAPTION = dict(fontSize=46, fontFamily="Inter", bold=True, color="#000000",
               background="#ffff00", x=50, y=87)
CREDIT = dict(fontSize=20, fontFamily="Inter", bold=False, color="#4a4a4a",
              background="#ececec", x=50, y=96.4, animation="none")

# cuts: (from, to) of the take.  captions: (from, to, words).  zooms: (from, to, scale, cx, cy[, "hide"]).
# `shown` is logged as RailReader2's window appears.
FILMS = {
    "review": dict(
        take="review-20261210-125802", title="RailMark: an AI review", credit=PAPER,
        cuts=[(1.3, "shown+1.6"), ("zoom", "end-0.2")],
        captions=[("plan+0.2", "apply-0.1", "An agent’s review: what to mark, and why"),
                  ("apply", "open-0.1", "railmark writes it into a copy of the PDF"),
                  ("open", "shown+1.6", "Open the marked copy"),
                  ("zoom", "pane-0.1", "Each remark sits on the words it is about"),
                  ("pane", "list-0.1", "…and each is listed, with its author"),
                  ("list", "end-0.2", "Highlight, squiggle, replacement, underline, note")],
        zooms=[]),
    "notes": dict(
        take="notes-20261210-123517", title="RailMark: notes out of a PDF", credit=PAPER,
        cuts=[(1.3, "end-0.15")],
        captions=[("extract+0.2", "read-0.1", "A paper you have highlighted and commented"),
                  ("read", "json-0.1", "Your notes as Markdown, under the paper’s headings"),
                  ("json", "export-0.1", "Or as JSON, for an agent to work with"),
                  ("export", "key:ctrl+l:3-0.1", "Or the whole paper, as Markdown"),
                  ("key:ctrl+l:3", "end-0.15", "…with its headings in place")],
        zooms=[]),
    "word": dict(
        take="word-20261210-125910", title="RailMark: a Word review, as a PDF review", credit=MADE_UP,
        cuts=[(0.5, "shown+1.3"), ("zoom", "end-0.2")],
        captions=[(0.6, "close", "A Word document, reviewed by two co-authors"),
                  ("close+0.1", "open", "railmark turns the review into PDF annotations"),
                  ("open+0.1", "shown+1.3", "…on a PDF of the original text"),
                  ("zoom", "pane", "Every change and comment, in its place"),
                  ("pane+0.1", "end-0.2", "Replies stay threaded; resolved stays resolved")],
        zooms=[]),
}


def build(o, name, f):
    cards = json.load(open(os.path.join(HERE, "cards.json")))
    take = Take(f["take"])
    cuts = [(take.at(a), take.at(b)) for a, b in f["cuts"]]
    p = o.call("createProject", title=f["title"], videoPath=take.video)
    pid = p["projectId"]
    call = lambda tool, **a: o.call(tool, projectId=pid, **a)
    doc = call("getCurrentDocument")
    for z in doc["zoomRanges"]:  # the zooms planned from the clicks; the film's own are placed below
        call("removeModifier", id=z["id"])
    call("setEditorSettings", **LOOK)
    first, asset = doc["clips"][0]["id"], doc["primaryAssetId"]

    # The timeline: title card, the cuts, end card. `starts` is where each cut begins on the film.
    title = call("importMedia", path=os.path.join(EDIT, "cards", name + "-title.mp4"), kind="video")["assetId"]
    end = call("importMedia", path=os.path.join(EDIT, "cards", name + "-end.mp4"), kind="video")["assetId"]
    call("setClipRange", clipId=first, sourceStartSec=cuts[0][0], sourceEndSec=cuts[0][1])
    call("insertClip", assetId=title, beforeClipId=first)
    for a, b in cuts[1:]:
        call("insertClip", assetId=asset, sourceStartSec=a, sourceEndSec=b)
    call("insertClip", assetId=end)
    t, starts = cards[name + "-title"]["seconds"], []
    for a, b in cuts:
        starts.append(round(t, 3)); t += b - a
    end_at, total = round(t, 3), round(t + cards[name + "-end"]["seconds"], 3)

    def at(anchor):  # an anchor of the take -> a second of the film
        sec = take.at(anchor)
        for (a, b), s in zip(cuts, starts):
            if a - 1e-6 <= sec <= b + 1e-6:
                return round(s + sec - a, 3)
        raise ValueError(f"{name}: {anchor} ({sec} s of the take) is cut out of the film")

    for a, b, scale, cx, cy, *hide in f["zooms"]:  # "hide": the pointer is idle there, and in the way
        call("addZoom", startSec=at(a), endSec=at(b), customScale=scale, focus=dict(cx=cx, cy=cy), focusMode="manual",
             hideCursor=bool(hide))
    shown = None
    for a, b, words in f["captions"]:  # a caption carried over a cut does not animate in again
        call("addAnnotation", startSec=at(a), endSec=at(b), text=words,
             animation="none" if words == shown else "rise", **CAPTION)
        shown = words
    call("addAnnotation", startSec=starts[0], endSec=end_at, text=f["credit"], **CREDIT)

    path = os.path.join(EDIT, name + ".mp4")
    if not os.environ.get("RM_DEMO_NO_EXPORT"):
        call("exportVideo", path=path, quality="good", fps=60)
    try:
        sheet = call("getContactSheet", count=24)
    except RuntimeError as e:   # seen once straight after an export (RailReader2's films); the film is not affected
        print(f"{name}: no contact sheet ({e})"); sheet = {}
    json.dump(dict(projectId=pid, film=path, take=f["take"], seconds=total, end_at=end_at, cuts=cuts, starts=starts,
                   sheet=sheet.get("_images")), open(os.path.join(EDIT, name + ".json"), "w"), indent=1)
    print(name, round(total, 2), "s", sheet.get("_images"))


if __name__ == "__main__":
    with OpenScreen(os.path.join(EDIT, "os"), image_dir=os.path.join(EDIT, "frames")) as o:
        for name in sys.argv[1:] or FILMS:
            build(o, name, FILMS[name])
