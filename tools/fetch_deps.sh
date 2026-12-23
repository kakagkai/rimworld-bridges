#!/usr/bin/env bash
# Downloads the mod DLLs the code compiles against. They stay in deps/ and are never committed or packaged.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p deps
fetch() { # repo, commit, path in repo
  local tmp; tmp=$(mktemp -d)
  git -C "$tmp" init -q
  git -C "$tmp" fetch -q --depth 1 --filter=blob:none "https://github.com/$1" "$2"
  git -C "$tmp" -c "remote.origin.url=https://github.com/$1" -c remote.origin.promisor=true -c remote.origin.partialclonefilter=blob:none show "$2:$3" > "deps/$(basename "$3")"
  rm -rf "$tmp"
  echo "$(basename "$3") $(stat -c %s "deps/$(basename "$3")") bytes"
}
fetch matathias/Empire-1_6-Continued b4eba925a2b7bc7cce9a7a2341d920743926d522 1.7/Assemblies/Empire.dll
fetch myszsoda/RimWar---Threaded 0df32f8b881876597414690a6381955eb4165df3 v1.7/Assemblies/RimWar.dll
fetch matathias/Empire-Outposts_and_Settlements 405eb3b44d596d91080f5f509540300548085521 References/Outposts.dll
fetch matathias/Empire-Outposts_and_Settlements 405eb3b44d596d91080f5f509540300548085521 1.7/Assemblies/EmpireVOE.dll
