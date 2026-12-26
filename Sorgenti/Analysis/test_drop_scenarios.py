"""0.29.3 regression: synthetic EDM structures, no copyrighted audio. Needs numpy+scipy only."""
import numpy as np, sys, os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from analyze import find_drops
sr=12000
def tt(d): return np.arange(int(sr*d))/sr
def kick_train(t,start,end,bpm=128,f=62,amp=.30):
    y=np.zeros_like(t); per=60/bpm
    k=start
    while k<end:
        age=t-k; m=(age>=0)&(age<.18)
        a=np.maximum(age,0); y+=m*amp*np.sin(2*np.pi*(f+40*np.exp(-a*30))*a)*np.exp(-a*14)
        k+=per
    return y
def hats(t,start,end,bpm=128,amp=.05,rng=None):
    rng=rng or np.random.default_rng(1)
    y=np.zeros_like(t); per=60/bpm/2; k=start
    while k<end:
        age=t-k; m=(age>=0)&(age<.04); y+=m*amp*rng.standard_normal(len(t))*np.exp(-np.maximum(age,0)*80); k+=per
    return y
def riser(t,start,end,amp=.18):
    m=(t>=start)&(t<end); p=(t-start)/(end-start)
    ph=2*np.pi*np.cumsum((300+2200*np.clip(p,0,1)**2)/sr)
    return m*amp*(0.3+p)*np.sin(ph)
def bass(t,start,end,bpm=128,amp=.28,f=55,sidechain=True):
    m=(t>=start)&(t<end); per=60/bpm
    env=np.ones_like(t)
    if sidechain: env=.35+.65*(1-np.exp(-((t-start)%per)*9))
    return m*amp*env*np.sin(2*np.pi*f*t)
def pad(t,start,end,amp=.06):
    m=(t>=start)&(t<end); return m*amp*(np.sin(2*np.pi*330*t)+np.sin(2*np.pi*392*t))
def scenario(name):
    d=70; t=tt(d); y=.01*np.random.default_rng(0).standard_normal(len(t))
    exp=[]
    if name=='classic':       # pad intro, build with riser+snare roll, 1 bar silence gap, drop
        y+=pad(t,0,20)+kick_train(t,10,20)*.5
        y+=riser(t,20,35)+kick_train(t,20,35)+hats(t,20,35)
        y+=pad(t,35,35.0)
        y+=kick_train(t,35.8,70)+bass(t,35.8,70)+hats(t,35.8,70,amp=.07)
        exp=[35.8]
    if name=='noGap_quietBuild':    # quiet breakdown, no riser, drop
        y+=pad(t,0,25,.10)+hats(t,10,25)
        y+=kick_train(t,25,70)+bass(t,25,70)+hats(t,25,70,amp=.07)
        exp=[25.0]
    if name=='two_drops':
        y+=kick_train(t,0,16)+hats(t,0,16)+pad(t,0,16,.08)
        y+=riser(t,16,24)+pad(t,16,24,.1)
        y+=kick_train(t,24,40)+bass(t,24,40)+hats(t,24,40)
        y+=pad(t,40,56,.12)+hats(t,48,56)+riser(t,52,56)
        y+=kick_train(t,56,70)+bass(t,56,70)+hats(t,56,70)
        exp=[24.0,56.0]
    if name=='already_loud_fill':   # loud groove, drum fill, no drop
        y+=kick_train(t,0,70)+bass(t,0,70)+hats(t,0,70)
        # snare-ish noise fill
        rng=np.random.default_rng(3)
        for s in (30.0,50.0):
            m=(t>=s)&(t<s+2); y+=m*.15*rng.standard_normal(len(t))*np.linspace(0,1,len(t)).clip(0,1)*0+m*.12*rng.standard_normal(len(t))
        exp=[]
    if name=='halftime_swell':      # slow swell without kick return
        y+=pad(t,0,70,.08)
        y+=riser(t,30,40,.25)
        exp=[]
    if name=='bass_enters_later':   # kick groove, bass enters 8s later = drop
        y+=kick_train(t,0,70)+hats(t,0,70)+pad(t,0,70,.05)
        y+=bass(t,32,70)
        exp=[32.0]
    return t,y.astype(np.float32),exp

def scenario_extra(name):
    d=70; t=tt(d); y=.01*np.random.default_rng(0).standard_normal(len(t)); exp=[]
    if name=='mid_chorus':           # loud mid-range melody enters, no low end: not a bass drop
        y+=kick_train(t,0,70,amp=.12)+hats(t,0,70)
        y+=((t>=30)&(t<60))*.30*(np.sin(2*np.pi*660*t)+np.sin(2*np.pi*990*t))
        exp=[]
    if name=='silent_gap_return':    # groove, 2 s of silence, groove returns with bass
        y+=kick_train(t,0,28)+bass(t,0,28)+hats(t,0,28)
        y+=kick_train(t,30,70)+bass(t,30,70)+hats(t,30,70)
        exp=[30.0]
    if name=='quiet_hum':
        exp=[]
    return t,y.astype(np.float32),exp
CASES=[(n,)+scenario(n) for n in ['classic','noGap_quietBuild','two_drops','already_loud_fill','halftime_swell','bass_enters_later']]
CASES+=[(n,)+scenario_extra(n) for n in ['mid_chorus','silent_gap_return','quiet_hum']]
bad=0
for name,t,y,exp in CASES:
    got=find_drops(y,sr,[],[])
    ok=len(got)==len(exp) and all(abs(a-b)<=.25 for a,b in zip(got,exp))
    print(f"{'PASS' if ok else 'FAIL'} {name:20s} expected={exp} got={got}")
    bad+=0 if ok else 1
assert bad==0,f"{bad} scenario(s) failed"
print(f"PASS {len(CASES)} synthetic structures")
