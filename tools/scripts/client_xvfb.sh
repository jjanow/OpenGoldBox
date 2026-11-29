#!/usr/bin/env bash
# Drive the remaster Client on a virtual X screen (never the user's desktop).
#
#   client_xvfb.sh start  :N [game args…]     Xvfb :N (XVFB_SCREEN, default 1920x1080) + metacity + the Client (via play.sh, or CLIENT_PROGRAM)
#   client_xvfb.sh key    :N KEY…             press each key: focus the window, keydown, hold, keyup
#                                             (xdotool names: space Return Escape 1 a F5 Up …; "sleep:0.5" waits)
#   client_xvfb.sh shot   :N OUT.png          screenshot of the game window
#   client_xvfb.sh frames :N OUTDIR COUNT [INTERVAL_S]
#                                             COUNT screenshots INTERVAL_S apart (default 0.1): for animations
#   client_xvfb.sh audio  :N OUT.wav SECONDS  record the Client's sound for SECONDS (runs in the background: start it,
#                                             then press keys)
#   client_xvfb.sh pad    :N CMD…             send each vpad.py command to this display's pad ("press A", "dpad down",
#                                             "axis RY 30000"…; "sleep:0.5" waits); needs VPAD=1 at start
#   client_xvfb.sh stop   :N                  stop the Client, its pad, metacity and Xvfb on :N (only that display)
#
# Pads: the Client runs in a bwrap sandbox whose /dev/input holds only this display's own virtual pad (VPAD=1 at
# start: the script starts tools/scripts/vpad.py on $CLIENT_HOME/vpad.fifo before the Client) or nothing at all
# (no VPAD). Virtual pads are system-wide and the Client takes the first pad it sees, so without this a parallel
# lane's pad drove other lanes' Clients (s76, s78). A pad started by hand with vpad.py is never seen by the Client:
# use VPAD=1 and `pad`. Keyboard and mouse come through X and are not affected.
#
# Settings, saves and the module cache go to a throwaway XDG home (CLIENT_HOME, default /tmp/goldbox-client-N) so the real ones stay
# untouched. Log: $CLIENT_HOME/client.log. CLIENT_PROGRAM runs another program instead of play.sh (e.g. a packaged
# build; until the Client and play.sh exist, any SDL/X11 program). WINDOW_NAME (default "Gold Box") is the window
# title to find. Sound goes to a PulseAudio null sink of its own (goldbox_xvfb_N), never the user's speakers; `audio`
# records that sink's monitor. Ported from OpenPhantasie's tools/scripts/client_xvfb.sh.
#
# Why each step: MonoGame/SDL polls key state once per frame, so a key is held HOLD seconds (default 0.12)
# instead of xdotool's instant press+release; the window is focused before every key; metacity gives the window a
# normal focus/activate path. Screenshots use xwd -root + ffmpeg crop, because `import -window` gives black frames.
set -euo pipefail

cmd=${1:?usage: client_xvfb.sh start|key|shot|frames|stop :N …}
disp=${2:?display, e.g. :77}
shift 2
[[ $disp =~ ^:[0-9]+$ ]] || { echo "display must look like :77" >&2; exit 1; }
num=${disp#:}
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
home=${CLIENT_HOME:-/tmp/goldbox-client-$num}
hold=${HOLD:-0.12}
sink=goldbox_xvfb_$num
export DISPLAY=$disp

xvfb_pid() { pgrep -x Xvfb -a | awk -v d="$disp" '$3 == d { print $1 }'; }
client_pid() {
  local p
  for p in $(pgrep -f '[G]oldBox\.Client\.dll' || true); do
    tr '\0' '\n' 2>/dev/null < "/proc/$p/environ" | grep -qx "DISPLAY=$disp" && echo "$p"
  done
  # The pid file may be stale (it is never deleted): use it only while that pid still runs on this display.
  if [[ -f $home/client.pid ]]; then
    p=$(cat "$home/client.pid")
    tr '\0' '\n' 2>/dev/null < "/proc/$p/environ" | grep -qx "DISPLAY=$disp" && echo "$p"
  fi
  return 0
}

window() {
  local w i
  for i in $(seq 1 ${WAIT_TICKS:-100}); do
    w=$(xdotool search --onlyvisible --name "${WINDOW_NAME:-Gold Box}" 2>/dev/null | tail -1 || true)
    [[ -n $w ]] && { echo "$w"; return; }
    sleep 0.2
  done
  echo "no Client window on $disp" >&2; exit 1
}

focus() {
  local w=$1
  xdotool windowactivate --sync "$w" >/dev/null 2>&1 || true
  xdotool windowfocus --sync "$w" >/dev/null 2>&1 || true
}

geometry() {  # prints WxH+X+Y of the window's client area
  local w=$1
  # xdotool can add a reparented window's relative offset twice (seen: +45,+93), cropping the game's top/left.
  # xwininfo distinguishes absolute root coordinates from the frame-relative position.
  xwininfo -id "$w" | awk '
    /Absolute upper-left X:/ { x = $4 }
    /Absolute upper-left Y:/ { y = $4 }
    /^  Width:/ { w = $2 }
    /^  Height:/ { h = $2 }
    END { printf "%dx%d+%d+%d\n", w, h, x, y }'
}

shoot() {  # window id, out file
  local g w h x y
  g=$(geometry "$1"); IFS='x+' read -r w h x y <<< "$g"
  xwd -root -silent | ffmpeg -loglevel error -y -f xwd_pipe -i - -vf "crop=$w:$h:$x:$y" -frames:v 1 "$2"
}

case $cmd in
  start)
    if [[ -z $(xvfb_pid) ]]; then
      Xvfb "$disp" -screen 0 "${XVFB_SCREEN:-1920x1080}x24" -nolisten tcp >/dev/null 2>&1 &
      for _ in $(seq 1 50); do xdpyinfo >/dev/null 2>&1 && break; sleep 0.1; done
    fi
    # Never fall back to the user's desktop: with no Xvfb, SDL would open the window on the Wayland session.
    xdpyinfo >/dev/null 2>&1 && [[ -n $(xvfb_pid) ]] || { echo "Xvfb $disp is not up; not starting the Client" >&2; exit 1; }
    pgrep -x metacity -a | grep -q -- "--display=$disp" ||
      { CANBERRA_DRIVER=null PULSE_SINK=$sink metacity --replace --display="$disp" >/dev/null 2>&1 & sleep 1; }
    mkdir -p "$home"
    command -v bwrap >/dev/null || { echo "bwrap is missing: the Client would see every pad on the machine" >&2; exit 1; }
    sandbox=(bwrap --dev-bind / / --tmpfs /dev/input)
    if [[ -n ${VPAD:-} ]]; then
      [[ -f $home/vpad.pid ]] && kill -0 "$(cat "$home/vpad.pid")" 2>/dev/null &&
        { echo "a pad already runs for $disp (stop first)" >&2; exit 1; }
      [[ -p $home/vpad.fifo ]] || mkfifo "$home/vpad.fifo"
      setsid python3 -I "$repo/tools/scripts/vpad.py" "$home/vpad.fifo" > "$home/vpad.log" 2>&1 &
      echo $! > "$home/vpad.pid"
      dev=
      for _ in $(seq 1 50); do
        dev=$(awk '/^device /{print $2}' "$home/vpad.log" 2>/dev/null)
        # udev sets the node's access list a moment after it appears
        [[ -n $dev && -r $dev && -w $dev ]] && break; dev=; sleep 0.1
      done
      [[ -n $dev ]] || { echo "the virtual pad did not come up (log $home/vpad.log)" >&2; exit 1; }
      sandbox+=(--dev-bind "$dev" "$dev")
      echo "pad $dev for $disp (send with: client_xvfb.sh pad $disp 'press A')"
    fi
    if command -v pactl >/dev/null && ! pactl list short sinks | awk '{print $2}' | grep -qx "$sink"; then
      pactl load-module module-null-sink sink_name="$sink" > "$home/sink.module"
    fi
    # OpenAL Soft would pick PipeWire directly and ignore PULSE_SINK: force its pulse backend.
    env -u WAYLAND_DISPLAY SDL_VIDEODRIVER=x11 ALSOFT_DRIVERS=pulse PULSE_SINK=$sink XDG_DATA_HOME=$home XDG_CONFIG_HOME=$home XDG_CACHE_HOME=$home setsid "${sandbox[@]}" "${CLIENT_PROGRAM:-$repo/play.sh}" "$@" > "$home/client.log" 2>&1 &
    echo $! > "$home/client.pid"
    w=$(WAIT_TICKS=900 window) # up to 3 minutes: play.sh may build first
    sleep 1
    echo "Client window $w on $disp; log $home/client.log"
    ;;
  key)
    w=$(window)
    for k in "$@"; do
      if [[ $k == sleep:* ]]; then sleep "${k#sleep:}"; continue; fi
      focus "$w"
      if [[ $k =~ ^F[0-9]+$ ]]; then
        # xdotool 3.20160805 sends a function key with Alt_L held on this keymap (it picks a level of the key's
        # CTRL+ALT type), and metacity grabs Alt+F2 (its run dialog), so the Client saw F2's release only ("F2
        # did nothing"). Send the bare keycode through XTEST instead (python3-xlib).
        python3 -I - "$disp" "$k" "$hold" <<'PY'
import sys, time
from Xlib import X, XK, display
from Xlib.ext import xtest
d = display.Display(sys.argv[1])
code = d.keysym_to_keycode(XK.string_to_keysym(sys.argv[2]))
xtest.fake_input(d, X.KeyPress, code); d.sync(); time.sleep(float(sys.argv[3]))
xtest.fake_input(d, X.KeyRelease, code); d.sync()
PY
        sleep 0.15
        continue
      fi
      xdotool keydown "$k"; sleep "$hold"; xdotool keyup "$k"; sleep 0.15
    done
    ;;
  shot)
    shoot "$(window)" "${1:?out file}"
    ;;
  frames)
    out=${1:?out dir}; count=${2:?count}; step=${3:-0.1}
    mkdir -p "$out"; w=$(window)
    for i in $(seq -w 1 "$count"); do shoot "$w" "$out/f$i.png"; sleep "$step"; done
    ;;
  pad)
    [[ -p $home/vpad.fifo && -f $home/vpad.pid ]] && kill -0 "$(cat "$home/vpad.pid")" 2>/dev/null ||
      { echo "no pad for $disp: start with VPAD=1" >&2; exit 1; }
    for c in "$@"; do
      if [[ $c == sleep:* ]]; then sleep "${c#sleep:}"; continue; fi
      [[ $c == quit ]] && { echo "use stop to remove the pad" >&2; exit 1; }
      n=$(grep -c . "$home/vpad.log" || true)
      echo "$c" > "$home/vpad.fifo"
      # vpad.py answers each command (ok/err) once it has been held and released: wait for that line
      for _ in $(seq 1 100); do (( $(grep -c . "$home/vpad.log") > n )) && break; sleep 0.05; done
      tail -1 "$home/vpad.log"
    done
    ;;
  audio)
    out=${1:?out.wav}; secs=${2:?seconds}
    timeout "$secs" parec -d "$sink.monitor" --file-format=wav "$out" || true
    ;;
  stop)
    for p in $(client_pid); do pkill -9 -P "$p" 2>/dev/null || true; kill -9 "$p" 2>/dev/null || true; done
    if [[ -f $home/vpad.pid ]] && p=$(cat "$home/vpad.pid") && kill -0 "$p" 2>/dev/null; then
      timeout 2 sh -c 'echo quit > "$1"' _ "$home/vpad.fifo" || true
      for _ in $(seq 1 20); do kill -0 "$p" 2>/dev/null || break; sleep 0.1; done
      kill -9 "$p" 2>/dev/null || true
    fi
    for p in $(pgrep -x metacity -a | awk -v d="--display=$disp" '$0 ~ d { print $1 }'); do kill "$p"; done
    p=$(xvfb_pid)
    if [[ -n $p ]]; then  # wait until it is gone, so a following start never meets a dying server
      kill "$p"; for _ in $(seq 1 50); do kill -0 "$p" 2>/dev/null || break; sleep 0.1; done
    fi
    # a second start on the same display overwrote sink.module and left a sink loaded; unload every one of ours.
    for m in $(pactl list short modules 2>/dev/null | awk -v s="sink_name=$sink" '$0 ~ (s "([ \t]|$)") { print $1 }'); do
      pactl unload-module "$m" || true
    done
    ;;
  *) echo "unknown command $cmd" >&2; exit 1 ;;
esac
