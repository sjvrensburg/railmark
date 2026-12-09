#!/bin/bash
# Records one demo take of RailMark with OpenScreen, in a private X11 session.
#
#   tools/demo/run-take.sh tools/demo/scripts/review.sh [--shot-only]
#
# RailMark is a command-line tool, so a take is a terminal (Ptyxis, full screen) in which the script
# types real commands, and the applications those commands open: RailReader2 to show a PDF's
# markup, LibreOffice to show a Word document. Everything runs in a session of its own, with HOME
# pointed into the take folder, so the reader's own settings, fonts, profiles and annotation
# sidecars are never read or written. Adapted from RailReader2's tools/demo/run-take.sh.
#
# A take is a folder tools/demo/out/<script>-<time>/ holding the OpenScreen recording (video and
# cursor track, no audio), input.jsonl (every key, pointer move, click and named step, in seconds
# from the recording's start), manifest.json, and home/ and work/ (the take's HOME and the folder
# the terminal works in).
#
# Needs: labwc, wlr-randr and Xwayland (or Xvfb), openbox, ptyxis, xdotool, ImageMagick (import),
# bc, bat, jq, OpenScreen (OPENSCREEN), the RailReader2 AppImage (RAILREADER2), railmark on
# PATH or RAILMARK, LibreOffice for the docx take, and the fonts (tools/demo/setup-fonts.sh).
set -u
HERE=$(cd "$(dirname "$0")" && pwd)
SCRIPT=$(realpath "$1"); MODE=${2:-record}

if [ -z "${RM_DEMO_INNER:-}" ]; then
  # A bus of its own: no portal on it can open a picker on the reader's desktop.
  RM_DEMO_INNER=1 exec dbus-run-session -- "$0" "$@"
fi

export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/$(id -u)}
OPENSCREEN=${OPENSCREEN:-/opt/Openscreen/openscreen}
RAILREADER2=${RAILREADER2:-$HOME/.local/bin/railreader2-linux-x86_64.AppImage}
RAILMARK=${RAILMARK:-$(command -v railmark)}
D=${RM_DEMO_DISPLAY:-77}; export DISPLAY=:$D
NAME=$(basename "$SCRIPT" .sh)
export TAKE_DIR=$HERE/out/$NAME-$(date +%Y%m%d-%H%M%S)
CACHE=${RM_DEMO_CACHE:-$HERE/cache}
TH=$TAKE_DIR/home; WORK=$TAKE_DIR/work
mkdir -p "$TAKE_DIR"/{os/c,os/s,os/d,bin} "$TH"/.config/glib-2.0/settings "$TH"/.local/share/fonts \
         "$TH"/.local/share/org.gnome.Ptyxis/palettes "$WORK" "$CACHE"
: > "$TAKE_DIR/input.jsonl"
PIDS=""
now() { date +%s.%N; }
cleanup() {
  # Everything the take started carries its folder in its command line (never kill by name: the
  # reader may be running their own copies).
  pkill -TERM -f -- "$TAKE_DIR/" 2>/dev/null; sleep 2; pkill -KILL -f -- "$TAKE_DIR/" 2>/dev/null
  for p in $PIDS; do kill "$p" 2>/dev/null; done
}
trap cleanup EXIT

# shellcheck disable=SC1090
. "$SCRIPT"        # defines DURATION, take(), and optionally setup_work() and prepare()

# The X server: a rootful Xwayland inside a headless labwc, so applications get hardware GL (see
# RailReader2's run-take.sh). RM_DEMO_X=xvfb forces Xvfb.
X_BACKEND=${RM_DEMO_X:-auto}
if [ "$X_BACKEND" = auto ]; then
  X_BACKEND=xvfb
  for n in /dev/dri/renderD*; do [ -r "$n" ] && [ -w "$n" ] && command -v labwc >/dev/null && command -v wlr-randr >/dev/null && command -v Xwayland >/dev/null && { X_BACKEND=xwayland; RENDER_NODE=$n; break; }; done
fi
if [ "$X_BACKEND" = xwayland ]; then
  RUN=$TAKE_DIR/run; mkdir -p "$RUN/labwc"; chmod 700 "$RUN"
  env -u WAYLAND_DISPLAY -u DISPLAY XDG_RUNTIME_DIR="$RUN" WLR_BACKENDS=headless WLR_RENDERER=gles2 \
    WLR_RENDER_DRM_DEVICE="${RENDER_NODE:-/dev/dri/renderD128}" WLR_LIBINPUT_NO_DEVICES=1 \
    labwc -C "$RUN/labwc" > "$TAKE_DIR/labwc.log" 2>&1 & PIDS="$PIDS $!"
  for _ in $(seq 1 50); do WSOCK=$(ls "$RUN" | grep -E '^wayland-[0-9]+$' | head -1); [ -n "$WSOCK" ] && break; sleep 0.1; done
  [ -n "$WSOCK" ] || { echo "labwc did not start (see $TAKE_DIR/labwc.log)" >&2; exit 1; }
  WAYLAND_DISPLAY="$RUN/$WSOCK" wlr-randr --output HEADLESS-1 --custom-mode 1920x1080
  env -u DISPLAY WAYLAND_DISPLAY="$RUN/$WSOCK" Xwayland :$D -geometry 1920x1080 -nolisten tcp \
    > "$TAKE_DIR/xwayland.log" 2>&1 & PIDS="$PIDS $!"; sleep 1.5
else
  Xvfb :$D -screen 0 1920x1080x24 -nolisten tcp & PIDS="$PIDS $!"; sleep 1.5
fi
unset WAYLAND_DISPLAY
GEOM=$(xdotool getdisplaygeometry 2>/dev/null)
echo "X server: $X_BACKEND ($GEOM)"
[ "$GEOM" = "1920 1080" ] || { echo "the X screen is '$GEOM', not 1920x1080" >&2; exit 1; }
openbox --config-file "$HERE/openbox-rc.xml" & PIDS="$PIDS $!"; sleep 1

# The take's HOME. RailReader2's settings (Core's ConfigDir is $HOME/.config/railreader2): the
# films' look, updates off, an author name so no question is asked.
CFG="$TH/.config/railreader2"; mkdir -p "$CFG"
cat > "$CFG/config.json" <<JSON
{"ui_font_scale": ${RM_DEMO_UI_SCALE:-2.25}, "dark_mode": ${RM_DEMO_DARK:-true},
 "rail_reading_line_fraction": 0.33, "annotation_author": "${RM_DEMO_AUTHOR:-Stefan}",
 "render_quality": 2${RM_DEMO_SETTINGS:+, $RM_DEMO_SETTINGS}}
JSON
cp "$HERE"/fonts/AtkinsonHyperlegibleMono-*.ttf "$TH/.local/share/fonts/"
cp "$HERE/term/railmark.palette" "$TH/.local/share/org.gnome.Ptyxis/palettes/"
# Ptyxis reads its settings through GSettings; the keyfile backend keeps them in the take's HOME.
U=5ad1c0de0b1e4d2f9a7e3c6b8d0f1a2b
cat > "$TH/.config/glib-2.0/settings/keyfile" <<KEYS
[org/gnome/Ptyxis]
profile-uuids=['$U']
default-profile-uuid='$U'
use-system-font=false
font-name='Atkinson Hyperlegible Mono ${RM_DEMO_TERM_FONT:-21}'
interface-style='dark'
restore-session=false
restore-window-size=false
prompt-on-close=false
audible-bell=false
cursor-blink-mode='off'
scrollbar-policy='never'

[org/gnome/Ptyxis/Profiles/$U]
label='railmark'
palette='railmark'
use-custom-command=true
custom-command='bash --noprofile --rcfile $TAKE_DIR/bashrc -i'
scroll-on-output=true
KEYS
cp "$HERE/term/bashrc" "$TAKE_DIR/bashrc"

# The commands the terminal finds: railmark, and railreader2, which opens a document in the
# AppImage in the background (so the prompt comes back) with absolute paths, so cleanup finds it.
cat > "$TAKE_DIR/bin/railreader2" <<SH
#!/bin/bash
args=(); for a in "\$@"; do [ -e "\$a" ] && a=\$(realpath "\$a"); args+=("\$a"); done
setsid env RR_DISABLE_UPDATES=1 '$RAILREADER2' "\${args[@]}" >> '$TAKE_DIR/rr.log' 2>&1 < /dev/null &
SH
ln -s "$RAILMARK" "$TAKE_DIR/bin/railmark"
# bat, jq and soffice come from /usr/bin (a link here would print this folder's path).
chmod +x "$TAKE_DIR/bin/railreader2"

# Everything from here on runs as the take's HOME.
export HOME=$TH XDG_CONFIG_HOME=$TH/.config XDG_DATA_HOME=$TH/.local/share XDG_CACHE_HOME=$CACHE \
       GSETTINGS_BACKEND=keyfile GDK_BACKEND=x11 TAKE_DIR WORK HERE
cd "$WORK"
declare -F setup_work >/dev/null && setup_work

ptyxis -s --new-window --working-directory="$WORK" > "$TAKE_DIR/ptyxis.log" 2>&1 &
for _ in $(seq 1 60); do xdotool search --onlyvisible --class "Ptyxis" >/dev/null 2>&1 && break; sleep 0.5; done
sleep 3
xdotool mousemove 1900 1060
declare -F prepare >/dev/null && prepare

if [ "$MODE" = --shot-only ]; then import -window root "$TAKE_DIR/calibrate.png"; echo "$TAKE_DIR/calibrate.png"; exit 0; fi

( export XDG_CONFIG_HOME="$TAKE_DIR/os/c" XDG_CACHE_HOME="$TAKE_DIR/os/s" XDG_DATA_HOME="$TAKE_DIR/os/d"
  unset GSETTINGS_BACKEND GDK_BACKEND
  timeout $((DURATION+60)) "$OPENSCREEN" record --duration "$DURATION" --project "$TAKE_DIR/take.openscreen" --json > "$TAKE_DIR/rec.out" 2>&1 ) &
REC=$!
until grep -q "Recording started" "$TAKE_DIR/rec.out" 2>/dev/null; do sleep 0.05; done
T0=$(now); WALL0=$(date -u +%FT%T.%NZ)
echo "$T0" > "$TAKE_DIR/t0.txt"
. "$HERE/lib.sh"
read -r PX PY <<< "${PTR_START:-1900 1060}"; xdotool mousemove $PX $PY
take
wait $REC
cp "$TAKE_DIR"/os/c/openscreen/recordings/* "$TAKE_DIR/" 2>/dev/null
python3 -I -c "
import json,sys
p=sys.argv[1]; d=json.load(open(p)); d['editor']['cursorSize']=float(sys.argv[2])
json.dump(d,open(p,'w'),indent=1)" "$TAKE_DIR/take.openscreen" "${RM_DEMO_CURSOR_SIZE:-1.1}"
cat > "$TAKE_DIR/manifest.json" <<JSON
{"script":"$NAME","duration_s":$DURATION,"display":"1920x1080","x_server":"$X_BACKEND",
 "t0_unix":$T0,"t0_utc":"$WALL0","railmark":"$("$RAILMARK" --version 2>/dev/null)",
 "note":"input.jsonl 't' is seconds after the recorder logged 'Recording started'; expect up to ~0.1 s skew to the first video frame"}
JSON
echo "take: $TAKE_DIR"
