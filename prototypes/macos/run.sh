#!/bin/zsh
# Starts the prototype with a working copy: ./run.sh [project.jilo]. The frames of your gestures are written on closing.
cd "${0:A:h}" && . ../../.tools/env.sh && dotnet build -c Release -v q --nologo || exit 1
[ -f work/Boardroom.jilo ] || bin/Release/net10.0/JiloMacPrototype --make work ../../desktop/Samples
bin/Release/net10.0/JiloMacPrototype "${1:-work/Boardroom.jilo}" --log "out/hand-$(date +%H%M%S).txt"
