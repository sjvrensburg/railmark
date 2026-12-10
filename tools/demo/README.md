# Demo films

Three short narrated films of RailMark and a feature reel, recorded unattended and repeatable. The
same pipeline as RailReader2's demo films (its `tools/demo/`), adapted for a command-line tool: a
take is a terminal in which the script types real commands, plus the applications those commands
open (RailReader2 to show a PDF's markup, LibreOffice to show a Word document).

| Film | Script | Shows |
|---|---|---|
| `review` | `scripts/review.sh` | An agent's markup plan (`inputs/review.json`) applied with `--apply-markup`, then the marked PDF and its Comments pane in RailReader2 |
| `notes` | `scripts/notes.sh` | A highlighted paper's notes as Markdown (`bat`), one JSON record, then `--export` and the exported paper's headings |
| `word` | `scripts/word.sh` | A reviewed Word document in LibreOffice (`inputs/make-proposal-docx.py`, made up), `--from-docx`, the result in RailReader2 |

```bash
tools/demo/fetch-paper.sh                      # the paper, once (untracked)
tools/demo/setup-fonts.sh                      # the website's fonts, once (untracked)
tools/demo/run-take.sh tools/demo/scripts/review.sh               # a take: tools/demo/out/review-<time>/
tools/demo/run-take.sh tools/demo/scripts/review.sh --shot-only   # just a picture of the start

cd tools/demo/edit
python3 make-cards.py          # title and end cards (cards.json)
python3 build-films.py         # the films, in OpenScreen (set each film's take= first)
python3 make-reel.py           # the reel, cut from the films
python3 make-vo.py             # the voice-over lines (vo.tsv), each checked by Whisper
python3 mix-vo.py              # <film>-vo.mp4: the films with their voice-over
```

Everything is written to `tools/demo/out/` (untracked); `out/edit/` holds the films, the reel and
their `-vo` versions.

Every time in the edit (a cut, a caption, a reel segment, a voice-over line) is an anchor in the
take's input log (`edit/timeline.py`: `apply+1.5`, `key:ctrl+l:3`, `shown+1.6`, `end+0.4`), so a new
take, a different cut or a voice of another pace is a rebuild, not a re-timing. `shown` is logged as
RailReader2's window appears, since how long it takes to open varies from take to take.

The voice is the VoxCPM2 speech server's locked voice `analyst`
([voxcpm2-speech-server](https://github.com/sjvrensburg/voxcpm2-speech-server), on
`127.0.0.1:8115`), with its default post: the voice isolator, which removes a steady ~197 Hz tone
the model puts under the speech. `make-vo.py` stops if the server answers with any other post (its
`/health` says whether the isolator is installed), and only renders lines whose words, voice or post
changed (`RM_DEMO_VO_FORCE=1` renders them all). `RM_DEMO_VO_ENGINE=phonon` (Rail Narrator's Phonon,
voice Maeve, as the first films had) or `=zonos` still work; `RM_DEMO_VO_DIR` keeps another voice's
lines beside the first, and `mix-vo.py` then writes `<film>-<dir>.mp4`.

## How a take is kept apart from the real desktop

- The session runs under its own `dbus-run-session`, with a rootful Xwayland inside a headless labwc
  (so applications get hardware GL), or Xvfb with `RM_DEMO_X=xvfb`. Nothing appears on a screen.
- `HOME` is the take's own `home/` folder for the terminal, railmark, RailReader2 and LibreOffice,
  so no settings, profiles, fonts or annotation sidecars of the reader's are read or written.
  Ptyxis reads its settings through GSettings' keyfile backend in that folder; its colours are
  `term/railmark.palette`, its font Atkinson Hyperlegible Mono (the website's), its shell
  `term/bashrc`.
- `railreader2` in the terminal is a small wrapper (`bin/railreader2` in the take) that opens the
  AppImage in the background with updates off.
- Cleanup finds what the take started by the take's folder in its command line, never by name.

## Writing a script

A script sets `DURATION` (seconds) and defines `take()`, and may define `setup_work()` (fill
`$WORK`, the terminal's folder, before the terminal starts) and `prepare()` (open something before
the recording starts). Besides RailReader2's helpers (`pause`, `step NAME`, `ptr_to X Y [ms]`,
`click_at`, `drag`, `wheel`, `zoom_wheel`, `key`, `shot NAME`; see `lib.sh`), there are `run TEXT`
(type a command at a brisk pace and press Enter) and `wait_win TITLE [SECONDS]`. `PTR_START` sets
where the pointer rests when the recording starts.

RailReader2's coordinates (UI scale 2.25, 1920x1080) are those of its own demo films: View is at
(205, 20), and the Comments pane is opened through View ▸ Side Panel ▸ Comments.

Knobs: `RM_DEMO_TERM_FONT` (21), `RM_DEMO_UI_SCALE` (2.25), `RM_DEMO_DARK` (true),
`RM_DEMO_AUTHOR` (Stefan), `RM_DEMO_SETTINGS` (extra RailReader2 `config.json` fields),
`RM_DEMO_DISPLAY` (77), `RAILREADER2`, `RAILMARK`, `OPENSCREEN`.

Needs labwc, wlr-randr, Xwayland, openbox, ptyxis, xdotool, ImageMagick, bc, bat, jq, LibreOffice,
OpenScreen, the RailReader2 AppImage and railmark; the edit phase also needs headless Chrome,
ffmpeg, whisper.cpp and the VoxCPM2 speech server with its voice `analyst` (or Rail Narrator's
Phonon library and model, `edit/phonon.py`, or a ZONOS3-Mini server).

## Inputs

- `inputs/review.json`: the plan the review film applies, five remarks on the abstract.
- `inputs/highlights.json`: the reader's highlights in the notes film, written into the paper by
  railmark before the take (the same PDF annotations RailReader2 would write).
- `inputs/make-proposal-docx.py`: the Word document of the word film. Its line spacing is Word's
  default, 1.08. (At 1.25, railmark 0.24.0 placed `--from-docx` tracked changes one line too high:
  #88, fixed in 0.24.1.)
