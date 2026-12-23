#!/usr/bin/env bash
# Drive the remaster Client on a virtual X screen (never the user's desktop).
#
#   client_xvfb.sh start  :N [game args…]     Xvfb :N (XVFB_SCREEN, default 1920x1080) + metacity + the Client (via play.sh, or CLIENT_PROGRAM)
#   client_xvfb.sh key    :N KEY…             press each key: focus the window, keydown, hold, keyup
#                                             (xdotool names: space Return Escape 1 a F5 Up …; "sleep:0.5" waits)
#   client_xvfb.sh shot   :N OUT.png [--settle MAX_S]
#                                             screenshot of the game window; --settle: shoot every 0.5 s until the
#                                             frame has not changed for SETTLE_STABLE s (default 1.5) or MAX_S passes,
#                                             keep the last (prints how long it took): for fights, walks and fades in
#                                             place of a guessed sleep and a second shot
#   client_xvfb.sh frames :N OUTDIR COUNT [INTERVAL_S]
#                                             COUNT screenshots INTERVAL_S apart (default 0.1): for animations
#   client_xvfb.sh audio  :N OUT.wav SECONDS  record the Client's sound for SECONDS (runs in the background: start it,
#                                             then press keys)
#   client_xvfb.sh pad    :N [--pad K] CMD…   send each vpad.py command to this display's pad K (default 1: "press A",
#                                             "dpad down", "axis RY 30000"…; "sleep:0.5" waits); needs VPAD=K or more
#   client_xvfb.sh unplug :N K                remove pad K (the Client sees it unplugged)
#   client_xvfb.sh plug   :N K                start pad K while the Client runs (again after unplug: plugged back in)
#   client_xvfb.sh stop   :N                  stop the Client, its pads, metacity and Xvfb on :N (only that display)
#
# Pads: the Client runs in a bwrap sandbox whose /dev/input holds only this display's own virtual pads (VPAD=N at
# start, N = 1, 2…: the script starts N tools/scripts/vpad.py, one at a time so they take slots 1..N in order, on
# $CLIENT_HOME/vpad.fifo, vpad2.fifo… before the Client) or nothing at all (no VPAD). Virtual pads are system-wide and
# the Client takes the first pad it sees, so without this a parallel lane's pad drove other lanes' Clients (s76,
# s78). A pad started by hand with vpad.py is never seen by the Client: use VPAD and `pad`, or `plug`. Keyboard and
# mouse come through X and are not affected. `plug` links the new pad's node into the running sandbox through a
# hidden view of the host's /dev/input ($CLIENT_HOME/hostinput, which SDL never scans).
#
# Settings, saves and the module cache go to a throwaway XDG home (CLIENT_HOME, default /tmp/goldbox-client-N) so the real ones stay
# untouched. Log: $CLIENT_HOME/client.log. CLIENT_PROGRAM runs another program instead of play.sh (e.g. a packaged
# build; until the Client and play.sh exist, any SDL/X11 program). WINDOW_NAME (default "Gold Box") is the window
# title to find. Sound goes to a PulseAudio null sink of its own (goldbox_xvfb_N), never the user's speakers; `audio`
# records that sink's monitor. Ported from OpenPhantasie's tools/scripts/client_xvfb.sh.
# The throwaway home starts with the player defaults, SKIP PAUSES on (s208): a key sent during a message pause is
# dropped (Enter, pad A or a click ends the pause; the fight's space / R3 / Alt-M / Alt-X still reach the AI check).
# Send keys after a pause, or put {"SkipPauses": false} in $CLIENT_HOME/goldbox/client.json for the original
# type-ahead.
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
(( ${disp#:} >= 10 )) || { echo "display $disp refused: rigs use :10 and up, never the user's desktop" >&2; exit 1; }
[[ ${DISPLAY:-} && ${disp#:} == $(d=${DISPLAY#*:}; echo "${d%%.*}") ]] && { echo "display $disp is this session's own display: refused" >&2; exit 1; }
export DISPLAY=$disp

xvfb_pid() { pgrep -x Xvfb -a | awk -v d="$disp" '$3 == d { print $1 }'; }
# Only an Xvfb one of our rig scripts started (GOLDBOX_RIG in its environment) is joined or stopped (s236: a run once
# landed on another session's display).
xvfb_ours() { local p; p=$(xvfb_pid); [[ -n $p ]] && tr '\0' '\n' 2>/dev/null < "/proc/$p/environ" | grep -qx 'GOLDBOX_RIG=1'; }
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

# Pad K's files: pad 1 keeps vpad.fifo / vpad.pid / vpad.log, pad K > 1 has vpadK.fifo / vpadK.pid / vpadK.log.
padf() { if [[ $1 == 1 ]]; then echo "$home/vpad.$2"; else echo "$home/vpad$1.$2"; fi; }
pad_alive() { [[ -p $(padf "$1" fifo) && -f $(padf "$1" pid) ]] && kill -0 "$(cat "$(padf "$1" pid)")" 2>/dev/null; }

start_pad() {  # pad K: start vpad.py on its fifo, wait for its device node, print the node
  local k=$1 dev= fifo log
  fifo=$(padf "$k" fifo); log=$(padf "$k" log)
  pad_alive "$k" && { echo "pad $k already runs for $disp (stop or unplug it first)" >&2; exit 1; }
  [[ -p $fifo ]] || mkfifo "$fifo"
  setsid python3 -I "$repo/tools/scripts/vpad.py" "$fifo" > "$log" 2>&1 &
  echo $! > "$(padf "$k" pid)"
  for _ in $(seq 1 50); do
    dev=$(awk '/^device /{print $2}' "$log" 2>/dev/null)
    # udev sets the node's access list a moment after it appears
    [[ -n $dev && -r $dev && -w $dev ]] && break; dev=; sleep 0.1
  done
  [[ -n $dev ]] || { echo "virtual pad $k did not come up (log $log)" >&2; exit 1; }
  echo "$dev"
}

stop_pad() {  # pad K: quit its vpad.py, so the device goes away as an unplugged pad
  local k=$1 p
  [[ -f $(padf "$k" pid) ]] && p=$(cat "$(padf "$k" pid)") && kill -0 "$p" 2>/dev/null || return 0
  timeout 2 sh -c 'echo quit > "$1"' _ "$(padf "$k" fifo)" || true
  for _ in $(seq 1 20); do kill -0 "$p" 2>/dev/null || break; sleep 0.1; done
  kill -9 "$p" 2>/dev/null || true
}

sandbox_pid() {  # the Client inside the sandbox (bwrap's outer process stays in the host's mount namespace)
  local p
  for p in $(client_pid); do
    [[ $(readlink "/proc/$p/ns/mnt") != "$(readlink /proc/self/ns/mnt)" && -d /proc/$p/root$home/hostinput ]] &&
      { echo "$p"; return; }
  done
  return 0
}

case $cmd in
  start)
    if [[ -z $(xvfb_pid) ]]; then
      GOLDBOX_RIG=1 Xvfb "$disp" -screen 0 "${XVFB_SCREEN:-1920x1080}x24" -nolisten tcp >/dev/null 2>&1 &
      for _ in $(seq 1 50); do xdpyinfo >/dev/null 2>&1 && break; sleep 0.1; done
    fi
    # Never fall back to the user's desktop: with no Xvfb, SDL would open the window on the Wayland session.
    [[ -z $(xvfb_pid) ]] || xvfb_ours || { echo "Xvfb $disp belongs to another session; pick a free number" >&2; exit 1; }
    xdpyinfo >/dev/null 2>&1 && [[ -n $(xvfb_pid) ]] || { echo "Xvfb $disp is not up; not starting the Client" >&2; exit 1; }
    pgrep -x metacity -a | grep -q -- "--display=$disp" ||
      { CANBERRA_DRIVER=null PULSE_SINK=$sink metacity --replace --display="$disp" >/dev/null 2>&1 & sleep 1; }
    mkdir -p "$home"
    command -v bwrap >/dev/null || { echo "bwrap is missing: the Client would see every pad on the machine" >&2; exit 1; }
    sandbox=(bwrap --dev-bind / / --tmpfs /dev/input)
    # Removable-drive mounts are hidden: an automount whose drive is absent made the bind of / fail (s132). The Client
    # reads nothing under /media.
    [[ -d /media ]] && sandbox+=(--tmpfs /media)
    npads=0
    if [[ -n ${VPAD:-} ]]; then npads=1; [[ $VPAD =~ ^[0-9]+$ ]] && npads=$VPAD; fi
    for ((k = 1; k <= npads; k++)); do
      dev=$(start_pad "$k")
      sandbox+=(--dev-bind "$dev" "$dev")
      opt=; ((k > 1)) && opt=" --pad $k"
      echo "pad $k $dev for $disp (send with: client_xvfb.sh pad $disp$opt 'press A')"
    done
    # A hidden view of the host's /dev/input for `plug` (a pad started after the Client): SDL scans /dev/input only,
    # so nothing in it is seen until `plug` links that one pad's node into the sandbox's /dev/input.
    ((npads > 0)) && sandbox+=(--dev-bind /dev/input "$home/hostinput")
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
    out=${1:?out file}; settle=0
    if [[ ${2:-} == --settle ]]; then settle=${3:?--settle takes a time in seconds}; shift 3; else shift 1; fi
    (($# == 0)) || { echo "shot: unknown arguments: $* (usage: shot :N OUT.png [--settle MAX_S])" >&2; exit 1; }
    [[ $settle =~ ^[0-9]+([.][0-9]+)?$ ]] || { echo "--settle takes seconds, e.g. 30" >&2; exit 1; }
    w=$(window)
    shoot "$w" "$out"
    if [[ $settle != 0 ]]; then
      # Item 17 (agent-efficiency s22): identical frames give identical PNG bytes (xwd + ffmpeg), so a hash compare
      # is enough. The one output file is rewritten in place each round, as a plain shot does. Timed by the clock
      # (ms), so MAX_S bounds the whole call, shot time included. "Settled" means unchanged for SETTLE_STABLE s, not
      # just between two shots: a screen that changes once a second gives two equal frames 0.5 s apart.
      ms() { local t=${EPOCHREALTIME/[.,]/}; echo $((10#$t / 1000)); }
      t0=$(ms); stable_ms=$(awk -v s="${SETTLE_STABLE:-1.5}" 'BEGIN { print int(s * 1000) }')
      end=$((t0 + $(awk -v s="$settle" 'BEGIN { print int(s * 1000) }')))
      last=$(md5sum < "$out"); since=$t0; ok=0
      while (( $(ms) + 500 < end )); do
        sleep 0.5; shoot "$w" "$out"; now=$(md5sum < "$out"); t=$(ms)
        if [[ $now != "$last" ]]; then last=$now; since=$t; elif ((t - since >= stable_ms)); then ok=1; break; fi
      done
      took=$(awk -v d="$(($(ms) - t0))" 'BEGIN { printf "%.1f", d / 1000 }')
      if ((ok)); then echo "settled after $took s"; else echo "not settled after $took s (last frame kept)"; fi
    fi
    ;;
  frames)
    out=${1:?out dir}; count=${2:?count}; step=${3:-0.1}
    mkdir -p "$out"; w=$(window)
    for i in $(seq -w 1 "$count"); do shoot "$w" "$out/f$i.png"; sleep "$step"; done
    ;;
  pad)
    k=1
    if [[ ${1:-} == --pad ]]; then k=${2:?pad number}; shift 2; fi
    pad_alive "$k" || { echo "no pad $k for $disp: start with VPAD=$k or more, or plug it" >&2; exit 1; }
    fifo=$(padf "$k" fifo); log=$(padf "$k" log)
    for c in "$@"; do
      if [[ $c == sleep:* ]]; then sleep "${c#sleep:}"; continue; fi
      [[ $c == quit ]] && { echo "use unplug or stop to remove a pad" >&2; exit 1; }
      n=$(grep -c . "$log" || true)
      echo "$c" > "$fifo"
      # vpad.py answers each command (ok/err) once it has been held and released: wait for that line
      for _ in $(seq 1 100); do (( $(grep -c . "$log") > n )) && break; sleep 0.05; done
      tail -1 "$log"
    done
    ;;
  unplug)
    k=${1:?pad number}
    pad_alive "$k" || { echo "no pad $k for $disp" >&2; exit 1; }
    dev=$(awk '/^device /{print $2}' "$(padf "$k" log)")
    stop_pad "$k"
    # A plugged pad's link would show the next device that takes its number (any program's) to this Client: it is
    # renamed out of the event* names (a rename, nothing deleted). A pad from the start is a bind of the old node,
    # which goes dead (mode 000) and is never opened again.
    cp=$(sandbox_pid)
    in=/proc/$cp/root/dev/input/${dev##*/}
    [[ -n $cp && -n $dev && -L $in ]] && mv -- "$in" "/proc/$cp/root/dev/input/unplugged-${dev##*/}-$(date +%s%N)"
    echo "pad $k unplugged from $disp"
    ;;
  plug)
    # A pad started while the Client runs (again after unplug, or a new one): its node is linked into the sandbox's
    # /dev/input through the hidden host view, so only this Client sees it, as a pad plugged in.
    k=${1:?pad number}
    cp=$(sandbox_pid)
    [[ -n $cp ]] || { echo "no Client started with VPAD on $disp: no pad can be plugged" >&2; exit 1; }
    # SDL opens a pad when udev announces it, once: the link must be there before the node appears. The kernel hands
    # out the lowest free number, so the link is made for that name first. When that name in the sandbox is an
    # unplugged pad's dead bind (mode 000, never opened), a placeholder pad takes the number and the next is tried;
    # the placeholders are stopped once the pad is in. A link the pad missed (another program took the number in
    # the same instant) is renamed out of the event* names at once, as unplug does.
    held=(); dev=
    for _ in 1 2 3 4 5 6; do
      n=0; while [[ -e /dev/input/event$n ]]; do n=$((n + 1)); done
      in=/proc/$cp/root/dev/input/event$n
      [[ -e $in || -L $in ]] || ln -s "$home/hostinput/event$n" "$in"
      dev=$(start_pad "$k")
      [[ $dev == /dev/input/event$n && -L $in ]] && break
      [[ -L $in ]] && mv -- "$in" "/proc/$cp/root/dev/input/unplugged-event$n-$(date +%s%N)"
      held+=("$(cat "$(padf "$k" pid)")"); echo none > "$(padf "$k" pid)"; dev=
    done
    for p in "${held[@]}"; do kill -9 "$p" 2>/dev/null || true; done
    [[ -n $dev ]] || { echo "no free node name for pad $k" >&2; exit 1; }
    echo "pad $k $dev plugged into $disp"
    ;;
  audio)
    out=${1:?out.wav}; secs=${2:?seconds}
    timeout "$secs" parec -d "$sink.monitor" --file-format=wav "$out" || true
    ;;
  stop)
    for p in $(client_pid); do pkill -9 -P "$p" 2>/dev/null || true; kill -9 "$p" 2>/dev/null || true; done
    for f in "$home"/vpad*.pid; do  # every pad of this display (vpad.pid, vpad2.pid…)
      [[ -f $f ]] || continue
      k=${f##*/vpad}; k=${k%.pid}; stop_pad "${k:-1}"
    done
    for p in $(pgrep -x metacity -a | awk -v d="--display=$disp" '$0 ~ d { print $1 }'); do kill "$p"; done
    p=$(xvfb_ours && xvfb_pid || true)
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
