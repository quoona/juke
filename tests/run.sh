#!/bin/sh
# Builds juke and checks it against the pretend Spotify, all parts at once. Pictures go to the folder given, if any.
cd "$(dirname "$0")" || exit 1
check=./e2e/bin/Release/net10.0/jukecheck
if [ "$(uname)" = Darwin ]; then
  alone="-r osx-arm64 --self-contained -p:PublishSingleFile=true"
  timeout() { perl -e 'alarm shift; exec @ARGV' "$@"; }
else
  check=$check.exe
  # As it is given to others: one file, nothing to install.
  [ -n "$PACK" ] && alone="-r win-x64 --self-contained -p:PublishSingleFile=true"
fi
dotnet publish ../src/Juke.csproj -c Release $alone -v q --nologo 2>&1 | grep -E "error|warn" | sort -u
dotnet build e2e/jukecheck.csproj -c Release -v q --nologo 2>&1 | grep -E "error|warn" | sort -u
# Two more as single files, for the update from one to the other.
case " ${PARTS:-update} " in *" update "*) for one in 0.0.1 9.9.9; do
  dotnet publish ../src/Juke.csproj -c Release ${alone:--r win-x64 --self-contained false -p:PublishSingleFile=true} -p:Version=$one -o e2e/bin/one/$one -v q --nologo 2>&1 | grep -E "error|warn" | sort -u
done;; esac
out=$(mktemp -d)
for part in ${PARTS:-setup playing finding elsewhere troubles stage sunrise nightdrive immersive plain restart update rough crew hours settings choices coffee rounds first}; do
  { timeout 100 "$check" $part ${1:+--pictures "$1"} > "$out/$part" 2>&1 || touch "$out/$part.bad"; } &
done
wait
bad=$(ls "$out" | grep -c "\.bad$")
cat "$out"/*
rm -r "$out"
[ "$bad" = 0 ]
