import re,glob,sys
funcs={}
cur=None
for f in sorted(glob.glob('C:/dev/spawn-native/spawn/recompiled/recomp_0*.cpp')):
    for line in open(f,encoding='utf-8',errors='replace'):
        m=re.match(r'// ---- (func_[0-9A-F]+) @',line)
        if m: cur=m.group(1); funcs[cur]=[]; continue
        m=re.match(r'\s*// 0x([0-9A-F]+): (\S+)',line)
        if m and cur: funcs[cur].append(m.group(2))
import json
json.dump(funcs,open('C:/dev/spawn-native/tools/funcs.json','w'))
print(len(funcs))
