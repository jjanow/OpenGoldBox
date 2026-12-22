#!/usr/bin/env bash
# WORK=/tmp/gb-... dkk_trace_keys.sh :N SHOT KEY... : send each key (or type:TEXT) 1.5 s apart to display :N,
# wait 3 s, then save $WORK/SHOT.png and a half-size copy $WORK/SHOTf.png to look at.
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; n=$2; shift 2
for k in "$@"; do case $k in type:*) "$R/dosbox_xvfb.sh" type "$d" "${k#type:}";; *) "$R/dosbox_xvfb.sh" key "$d" "$k";; esac; sleep 1.5; done
sleep 3; "$R/dosbox_xvfb.sh" shot "$d" "$W/$n.png" >/dev/null
python3 -c "
from PIL import Image
im=Image.open('$W/$n.png'); im.resize((320,im.size[1]//2)).save('$W/${n}f.png')"
