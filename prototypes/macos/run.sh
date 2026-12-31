#!/bin/zsh
# Starts the prototype with a working copy: ./run.sh [project.jilo]. The frames of your gestures are written on closing.
project="${1:-}"
if [[ -n "$project" && "$project" != /* ]]; then
    project="$PWD/$project"
fi

cd "${0:A:h}" && . ./sdk.sh && dotnet build -c Release -m:1 -p:UseSharedCompilation=false -v q --nologo || exit 1
bin=bin/Release/net10.0/JiloMacPrototype
if [[ -z "$project" ]]; then
    project=work/Boardroom.jilo
    [[ -f "$project" ]] || "$bin" --make work ../../desktop/Samples || exit 1
fi
exec "$bin" "$project" --log "out/hand-$(date +%H%M%S).txt"
