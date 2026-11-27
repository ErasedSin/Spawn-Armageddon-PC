#!/bin/sh
# Regenerates the recompiled code and copies only the files that changed,
# so MSVC rebuilds just those.
set -e
cd /c/dev/spawn-native
rm -rf gen-tmp; /usr/bin/mkdir gen-tmp
gcrecomp/build/Release/gcrecomp_recompiler.exe disc/sys/main.dol --output gen-tmp --project Spawn --trace --hooks spawn/hooks.txt --extra-funcs spawn/extra_funcs.txt | tail -2
changed=0
for f in gen-tmp/*; do
    b=$(basename "$f")
    if ! cmp -s "$f" "spawn/recompiled/$b"; then cp "$f" "spawn/recompiled/$b"; changed=$((changed+1)); fi
done
rm -rf gen-tmp
echo "changed files: $changed"
