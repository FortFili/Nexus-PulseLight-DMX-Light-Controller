"""Independent numerical check of the extended score policy; not a C# execution."""
from bisect import bisect_left
from math import ceil

def plan(start,end,bpm,energy,phase):
    beat=60/bpm
    beats=[phase+i*beat for i in range(ceil(end/beat)+2)]
    cues=[]; next_at=start
    while next_at+.65<=end:
        idx=bisect_left(beats,next_at)
        at=start if not cues else beats[idx]
        if at+.65>end: break
        duration=min(end-at,.85,max(beat*(.4+.4*energy),.65+.20*energy))
        if duration<.65-1e-8: break
        cues.append((at,at+duration));next_at=at+duration+3
    return cues if len(cues)>=3 else []

tests=0;selected=0
for bpm in range(60,201):
    for energy in (.55,.7,.85,1):
        for duration in (8,9,12,16,24,32,64):
            for phase in (0,.07,.19):
                cues=plan(4,4+duration,bpm,energy,phase)
                assert all(4<=a<b<=4+duration+1e-8 and .65-1e-8<=b-a<=.85+1e-8 for a,b in cues)
                assert all(y-x>=3-1e-8 for (_,x),(y,_) in zip(cues,cues[1:]))
                if cues:
                    assert cues[0][0]==4 and len(cues)>=3
                    selected+=1
                tests+=1
assert len(plan(4,32,100,1,0))>=3
print(f'PASS {tests} independent schedule cases; {selected} selected arrangements')
