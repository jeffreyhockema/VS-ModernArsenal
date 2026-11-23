#!/bin/bash
# Re-download the source material (untrusted data) into $SOUNDDL. Only ffmpeg ever reads these files.
# Only .wav/.ogg/.mp3 members are extracted from archives (no executables/scripts).
set -e
DL="${SOUNDDL:-./sounddl}"; mkdir -p "$DL"/{oga-firearm-lib,oga-reload,oga-clipload,oga-clicks2,oga-clickclips,oga-metalwood,oga-swishes,oga-chunky,oga-muffled,oga-boompack,oga-bang,oga-impacts,freesound}
O=https://opengameart.org/sites/default/files
(cd "$DL/oga-firearm-lib" && curl -sLo lib.7z "$O/Prepared%20SFX%20Library.7z" && tar -xf lib.7z --include="*.wav" --include="*.csv")   # bsdtar reads 7z
(cd "$DL/oga-reload" && for f in assaultriflereload1_0 gunreload1 shotguncock_0; do curl -sLO "$O/$f.wav"; done)
(cd "$DL/oga-clipload" && for f in clipload1 clipload2; do curl -sLO "$O/$f.wav"; done)
(cd "$DL/oga-clicks2" && curl -sLO "$O/equipmentclicks.wav")
(cd "$DL/oga-clickclips" && curl -sLO "$O/Click_Clips.zip" && unzip -oq Click_Clips.zip "*.wav")
(cd "$DL/oga-metalwood" && curl -sLO "$O/100-CC0-wood-metal-SFX.zip" && unzip -oq 100-CC0-wood-metal-SFX.zip "*.ogg")
(cd "$DL/oga-swishes" && curl -sLO "$O/swishes.zip" && unzip -oq swishes.zip "swishes/*.wav")
(cd "$DL/oga-chunky" && curl -sLo chunky.mp3 "$O/Chunky%20Explosion.mp3")
(cd "$DL/oga-muffled" && curl -sLo muffled.wav "$O/NenadSimic%20-%20Muffled%20Distant%20Explosion.wav")
(cd "$DL/oga-boompack" && curl -sLO "$O/boom_pack.zip" && unzip -oq boom_pack.zip "*.wav")
(cd "$DL/oga-bang" && curl -sLO "$O/25-CC0-bang-sfx.zip" && unzip -oq 25-CC0-bang-sfx.zip "*.ogg")
(cd "$DL/oga-impacts" && curl -sLO "$O/impacts.zip" && unzip -oq impacts.zip "*.wav")
# Freesound public HQ previews: the sound page exposes https://cdn.freesound.org/previews/<..>/<id>_<..>-hq.mp3
fs(){ u=$1; id=$2; p=$(curl -sL -A "Mozilla/5.0" "https://freesound.org/people/$u/sounds/$id/" | grep -oE 'previews/[^"]+hq\.mp3' | head -1); curl -sL "https://cdn.freesound.org/$p" -o "$DL/freesound/$id.mp3"; }
fs MaximBomba 432141; fs nioczkus 396331; fs SecureSubset 787669; fs Zott820 370344; fs Zott820 370345; fs Krovi 613801
fs ngphil22 233320; fs unfa 609587; fs qubodup 171106; fs FlashTrauma 398283; fs ricexzeeb 262598; fs rammbostein 263459
fs Nox_Sound 490309; fs Kodack 256912; fs nettimato 387240; fs natures.secret 685445; fs CGEffex 93837
fs Patrick_Corra 466453; fs ryanconway 161622; fs Baelphazoar 568007; fs Baelphazoar 568008; fs CosmicEmbers 387482; fs Dpoggioli 213607
# v06-launchers: no new downloads; the M79/M203/dud sounds reuse the already fetched rubberduck packs (oga-bang, oga-metalwood) and NenadSimic's muffled explosion.

# ---- v06g gun pack: extra Freesound clips (CC0 / CC BY 4.0), into $SOUNDDL_V06G (default %TEMP%/ma-v06g-sounddl) ----
# Usage: SOUNDDL_V06G=... bash fetch.sh  (re-runs the whole script; to fetch only these, source the fs helper and run the lines below)
DLG="${SOUNDDL_V06G:-${TEMP:-/tmp}/ma-v06g-sounddl}"; mkdir -p "$DLG/freesound"
fsg(){ u=$1; id=$2; p=$(curl -sL -A "Mozilla/5.0" "https://freesound.org/people/$u/sounds/$id/" | grep -oE 'previews/[^"]+hq\.mp3' | head -1); curl -sL "https://cdn.freesound.org/$p" -o "$DLG/freesound/$id.mp3"; }
SERO='ser%C3%B8ut%C5%8Dnin--depriv%C9%99d'
fsg smill.and.welson 698492; fsg smill.and.welson 698487; fsg smill.and.welson 858556; fsg smill.and.welson 858557
fsg smill.and.welson 880305; fsg smill.and.welson 880302; fsg C-V 523402; fsg JesterWhoo 706980
fsg $SERO 725398; fsg $SERO 725399; fsg Dredile 177863; fsg $SERO 693125; fsg ajoyce86 240698
fsg sentryx86 52202; fsg rammbostein 436070; fsg MrGungus 773860; fsg moosegravy 431830
