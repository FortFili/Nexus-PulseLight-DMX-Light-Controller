"""Independent reference checks; does not compile or run C# or operate hardware."""
import math
from itertools import groupby
from pathlib import Path
import numpy as np

root=Path(__file__).resolve().parents[1]
def smooth(x):
    x=np.clip(x,0,1)
    return x*x*(3-2*x)
clock=np.arange(0,40,.05)
count=0
for n in range(2,8):
    for i in range(n):
        d=abs(i-(n-1)/2)
        vals=(.42+.58*smooth(.5+.5*np.cos(math.tau*clock/8-i*math.tau/n)),
              smooth(1-abs(i-(n-1)*smooth(.5+.5*np.cos(math.tau*clock/12)))/1.6),
              .5+.5*smooth(.5+.5*np.cos(math.tau*clock/8+d*.9)),
              .12+.88*np.maximum(0,np.cos(math.tau*clock/8-i*math.tau/n)))
        for v in vals:
            assert np.isfinite(v).all() and v.min()>=0 and v.max()<=1+1e-12
            count+=len(v)
print('PASS independent envelopes:',count)
# Reference theme planning: consecutive cues retain colour and white assignment.
colors=['Red','Amber','Blue','Violet','Green','White']
drops=['RedWhite','Red','BlueWhite','Blue','AmberWhite','Amber','GreenWhite','Green','VioletWhite','Violet','White']
sections=['Intro']*3+['Groove']*6+['Build']*3+['Drop']*24+['Break']*3+['Drop']*10
checks=0
for hold in range(1,5):
    block=db=paired=held=0;last=None;chosen='Red';white_first=False;plan=[]
    for sec in sections:
        if sec!=last or held>=hold:
            if sec=='Drop': nxt=drops[db%len(drops)];db+=1
            else: nxt=colors[block%len(colors)];block+=1
            if nxt==chosen and plan:
                if sec=='Drop': nxt=drops[db%len(drops)];db+=1
                else: nxt=colors[block%len(colors)];block+=1
            chosen=nxt;held=0
            white_first=chosen!='White' and chosen.endswith('White') and paired%2==0
            if chosen!='White' and chosen.endswith('White'):paired+=1
        plan.append((sec,chosen,white_first));held+=1;last=sec
    assert len(plan)==len(sections)
    assert all(len(list(group))<=hold for _,group in groupby(plan))
    assert plan[12][1]=='RedWhite' and plan[12][2]
    assert any(s=='Drop' and t in ('Red','Blue','Green') for s,t,_ in plan)
    assert all(not w or (t!='White' and t.endswith('White')) for _,t,w in plan)
    checks+=5
print('PASS independent theme checks:',checks)
# Guard source-level connection points; these are not runtime tests.
src=(root/'Core/ConcertPlayback.cs').read_text();ui=(root/'PulseLight/MusicDesk.cs').read_text();stro=(root/'Core/StrobeRouting.cs').read_text()
assert src.index('ColorThemes.Compose')<src.index('for(int i=0;i<count;i++)')
assert src.index('CinematicLayers.RenderHeadPalette')<src.index('ColorThemes.Apply')<src.index('data[i*ids.Length+j]')
assert 'Theme=performances' not in ui and 'Themes=performances' in ui
assert 'track.SpatialPhraseCommands' in stro
print('PASS 4 source wiring checks')
