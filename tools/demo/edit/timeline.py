"""Times for the edit scripts, written as anchors in a take's input log instead of bare seconds.

An anchor is a number (seconds) or EVENT[+-OFFSET], where EVENT names something run-take.sh logged in
the take's input.jsonl:

    zoom            the take script's `step zoom`
    key:space       the first press of Space      (key:ctrl+l:3 is the third press of Ctrl+L)
    click:3         the third click;  also dblclick, down, up, type, wheel
    apply+1.5       1.5 s after `step apply`
    "6.5"           a bare second of the take, as a string where an anchor is expected

So a caption, a cut or a voice-over line stays on its action when a take is recorded again (RailReader2
may take longer to open), or when another voice needs the lines moved. build-films.py writes
<film>.json (its cuts, and where each lands on the film); make-reel.py writes reel.json. Film (and
reel) times add two anchors of their own: `title+0.4` (from the film's first frame) and `end+0.4`
(from the end card's first frame). Ported from RailReader2's tools/demo/edit/timeline.py.
"""
import glob, json, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "out"))
EDIT = os.path.join(OUT, "edit")
# The window inside a film's frame (OpenScreen's padding 36 at 1920x1080), measured on an exported frame.
INNER_X, INNER_Y, INNER_W, INNER_H, RADIUS = 138, 78, 1643, 924, 14
NUMBER = re.compile(r"-?\d+(?:\.\d+)?")


def split(anchor):
    """'apply+1.5' -> ('apply', 1.5);  'key:ctrl+l:3-0.1' -> ('key:ctrl+l:3', -0.1)."""
    m = re.fullmatch(r"(.+?)([+-]\d+(?:\.\d+)?)?", anchor)
    return m.group(1), float(m.group(2) or 0)


class Take:
    def __init__(self, name):
        self.name, self.dir = name, os.path.join(OUT, name)
        self.events = [json.loads(l) for l in open(os.path.join(self.dir, "input.jsonl")) if l.strip()]
        self.video = glob.glob(os.path.join(self.dir, "recording-*.mp4"))[0]

    def at(self, anchor):
        """An anchor -> a second of the take's recording."""
        if isinstance(anchor, (int, float)):
            return float(anchor)
        if NUMBER.fullmatch(anchor):
            return float(anchor)
        event, offset = split(anchor)
        kind, _, rest = event.partition(":")
        arg, nth = rest, 1
        if rest.rpartition(":")[2].isdigit():
            arg, nth = rest.rpartition(":")[0], int(rest.rpartition(":")[2])
        if rest.isdigit() and kind != "key":
            arg, nth = "", int(rest)
        hits = [e["t"] for e in self.events
                if (e["ev"] == "step" and not rest and e["name"] == kind)
                or (e["ev"] == kind and (not arg or e.get("key") == arg))]
        if len(hits) < nth:
            raise ValueError(f"{self.name}: nothing in input.jsonl for '{event}'")
        return round(hits[nth - 1] + offset, 3)


class Film:
    """A built film: <film>.json, as build-films.py (or make-reel.py, for the reel) wrote it."""
    def __init__(self, name):
        self.name = name
        self.info = json.load(open(os.path.join(EDIT, name + ".json")))
        self.take = Take(self.info["take"]) if self.info.get("take") else None

    def at(self, anchor):
        """An anchor -> a second of the film. A bare number is already a second of the film."""
        if isinstance(anchor, (int, float)):
            return float(anchor)
        event, offset = split(anchor)
        if event == "title":
            return offset
        if event == "end":
            return round(self.info["end_at"] + offset, 3)
        if "segments" in self.info:   # the reel: 'review:zoom+0.2' is a moment of the film review
            film, _, rest = anchor.partition(":")
            sec = Film(film).at(rest)
            for s in self.info["segments"]:
                if s["film"] == film and s["from"] - 1e-6 <= sec <= s["to"] + 1e-6:
                    return round(s["at"] + sec - s["from"], 3)
            raise ValueError(f"{self.name}: {anchor} ({sec} s of {film}) is not in the reel")
        return self.from_take(self.take.at(anchor), anchor)

    def from_take(self, sec, anchor=None):
        """A second of the take -> a second of the film."""
        for (a, b), s in zip(self.info["cuts"], self.info["starts"]):
            if a - 1e-6 <= sec <= b + 1e-6:
                return round(s + sec - a, 3)
        raise ValueError(f"{self.name}: {anchor or sec} ({sec} s of the take) is cut out of the film")
