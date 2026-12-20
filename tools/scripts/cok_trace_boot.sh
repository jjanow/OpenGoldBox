#!/usr/bin/env bash
# Interactive traced CoK v1.2 boot (test copies only):  WORK=/tmp/gb-... cok_trace_boot.sh :N TAG [SAVEDIR]
# Builds a traced test copy in $WORK/i_TAG, starts DOSBox-X on Xvfb display :N (dosbox_xvfb.sh, null sound),
# answers START's set-up questions, loads save slot A (from SAVEDIR if given, else the shipped party), picks
# Begin Adventuring and answers the journal question. Leaves the game running; the E9 log is $WORK/i_TAG.log.
# Then send keys with cok_trace_keys.sh and turn the log into a trace with  sed 's/.*E9h: //'  on its E9h lines.
set -e
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; t=$2; g=$W/i_$t
python3 -I "$R/cok_dosbox_game.py" "${GOLDBOX_COK_DIR:?}" "$g" --trace >/dev/null
[ -n "$3" ] && cp "$3"/* "$g/SAVE/"
export OUT=$W/iout_$t DEADLINE=${DEADLINE:-1500} MACHINE=ega CYCLES=10000 CONF_EXTRA=$'[dosbox]\nbochs debug port e9 = true\n[log]\nlogfile='$W/i_$t.log
T=$R/dosbox_xvfb.sh
$T start "$d" "$g" $'ECLTRACE\nSTART' >/dev/null
k() { "$T" key "$d" "$@"; }
sleep 7; k 2; sleep 1.5; k 6; sleep 1.5; k 3; sleep 3; k Return; sleep 8; k Return; sleep 5; k Return; sleep 6
k Down Down Return; sleep 3; k shift+a; sleep 6; k Down Down Down Down Down; sleep 1; k Return; sleep 6
"$T" type "$d" x; k Return; sleep 8
echo booted
