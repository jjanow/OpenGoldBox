#!/usr/bin/env bash
# Record one Champions of Krynn v1.2 ECL trace under DOSBox-X on a private Xvfb (sound off).
#
#   cok_trace_record.sh NAME :N [SAVEDIR] -- KEY...
#
# Builds a fresh traced test copy (cok_dosbox_game.py --trace) from $GOLDBOX_COK_DIR in $WORK (a scratch folder you
# made, e.g. with scratch-mk), copies SAVEDIR/* (test save files) over its SAVE\ slot A, boots START.EXE through
# ECLTRACE.COM to the loaded slot A, sends KEY... and writes $WORK/NAME.trace (the port-E9 lines).
# Boot keys: 2 (EGA), 6 (silent), 3 (no mouse or joystick), Return (save path C:\SAVE), Return (SSI logo), Return
# (title), Down Down Return (Load Saved Game), shift+a (slot A: the letter is upper case), Down x5 Return (Begin
# Adventuring), "x" Return (journal word, patched to accept anything).
# KEY: an xdotool key name, sleep:SECONDS, shot:TAG ($WORK/NAME_TAG.png) or type:TEXT.
# Env: WORK (required), GOLDBOX_COK_DIR (required), DEADLINE (s, default 600). Method: docs/re/dosbox-trace-method.md.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
name=${1:?NAME}; disp=${2:?display :N}; shift 2
savedir=
if [[ ${1:-} != -- ]]; then savedir=${1:-}; shift; fi
[[ ${1:-} == -- ]] && shift
W=${WORK:?set WORK to a scratch folder}; src=${GOLDBOX_COK_DIR:?set GOLDBOX_COK_DIR}
u=$(date +%s%N); g=$W/g_${name}_$u; log=$W/${name}_$u.log
python3 -I "$here/cok_dosbox_game.py" "$src" "$g" --trace > /dev/null
if [[ -n $savedir ]]; then cp "$savedir"/* "$g/SAVE/"; fi
export OUT=$W/out_${name}_$u DEADLINE=${DEADLINE:-600} MACHINE=ega CYCLES=10000
export CONF_EXTRA=$'[dosbox]\nbochs debug port e9 = true\n[log]\nlogfile='$log
T=$here/dosbox_xvfb.sh
$T start "$disp" "$g" $'ECLTRACE\nSTART' > /dev/null
trap '$T stop "$disp"' EXIT
k() { $T key "$disp" "$@"; }
sleep 7; k 2; sleep 1.5; k 6; sleep 1.5; k 3; sleep 3; k Return; sleep 8; k Return; sleep 5; k Return; sleep 6
k Down Down Return; sleep 3; k shift+a; sleep 6; k Down Down Down Down Down; sleep 1; k Return; sleep 6
$T type "$disp" x; k Return; sleep 8
for key in "$@"; do
  case $key in
    shot:*) $T shot "$disp" "$W/${name}_${key#shot:}.png" > /dev/null ;;
    type:*) $T type "$disp" "${key#type:}" ;;
    *) k "$key" ;;
  esac
done
sleep 2
$T stop "$disp"; trap - EXIT
grep -a 'E9h' "$log" | sed 's/.*E9h: //' > "$W/$name.trace"
echo "$name: $(grep -c '^E ' "$W/$name.trace") instructions, $W/$name.trace"
