import numpy as np
from scipy.signal import lfilter
from math import exp, log, sqrt, floor
hop=.02; rate=12000

def calc(x):
    n=len(x)//240
    low=lfilter([1-exp(-2*np.pi*150/rate)],[1,-exp(-2*np.pi*150/rate)],x)
    low2=lfilter([1-exp(-2*np.pi*2000/rate)],[1,-exp(-2*np.pi*2000/rate)],x)
    rms=lambda a: np.sqrt(np.mean(a.reshape(-1,240)**2,axis=1))
    e,l,m,h=map(rms,(x,low,low2-low,x-low2));
    le,lb,lh=np.log1p(35*e),np.log1p(50*l),np.log1p(70*h)
    nov=.35*np.maximum(0,np.diff(le,prepend=0))+.5*np.maximum(0,np.diff(lb,prepend=0))+.15*np.maximum(0,np.diff(lh,prepend=0));base=lfilter([.04],[1,-.96],nov);nov=np.maximum(0,nov-.7*base)
    q=lambda a,p: np.sort(a)[int((len(a)-1)*p)]
    onset=np.clip(nov/max(.08,q(nov,.985)),0,1);cen=onset-onset.mean()
    def tempo(fr,to,prior):
        best=(-float('inf'),prior,0)
        for lag in range(15,44):
            v=cen[fr+lag:to];w=cen[fr:to-lag];cor=float(v@w)/max(1e-12,float(np.sqrt((v@v)*(w@w)))) if len(v) else 0
            bpm=60/(hop*lag);score=cor*(.85+.15*exp(-log(bpm/125)**2*3))-.04*abs(log(lag/prior))
            if score>best[0]:best=(score,lag,cor)
        return best[1:]
    lag,corr=tempo(0,n,25);period=lag*hop
    if corr<.08:lag=25;period=.5
    periods=[];prior=lag
    for i in range(0,n,400):
        ll,cc=tempo(max(0,i-600),min(n,i+600),prior)
        if cc>.13:prior=ll
        periods.append(prior*hop)
    phase=max(range(lag),key=lambda p:np.mean([max(onset[i],onset[max(0,i-1)]*.8,onset[min(n-1,i+1)]*.8) for i in range(p,n,lag)]))
    pred=phase*hop if corr>=.08 else 0;beats=[];dur=n*hop
    while pred<dur:
        f=pred/8;i=min(int(f),len(periods)-1);lp=(periods[i]+(periods[min(i+1,len(periods)-1)]-periods[i])*(f-floor(f))) if corr>=.08 else period
        center=round(pred/hop);radius=round(lp*.18/hop);candidates=range(max(0,center-radius),min(n-1,center+radius)+1)
        if not candidates:break
        pick=max(candidates,key=lambda i:onset[i]-.10*abs(i-center)/max(1,radius));peak=onset[pick]-.10*abs(pick-center)/max(1,radius)
        actual=pick*hop if corr>=.08 and peak>.18 else pred
        if not beats or actual>beats[-1]+lp*.55:beats.append(actual)
        pred+=lp+np.clip(actual-pred,-lp*.12,lp*.12)*.55
    # replicate legacy map
    en=np.sqrt(np.mean(x.reshape(-1,rate)**2,axis=1));lo=np.sqrt(np.mean(low.reshape(-1,rate)**2,axis=1));ch=np.mean(np.abs(np.diff(x,prepend=0)).reshape(-1,rate),axis=1);sc=.6*en+.4*lo;med=np.sort(sc)[len(sc)//2];upper=q(sc,.8)
    av=lambda a,b: np.mean(sc[max(0,a):max(max(0,a)+1,min(len(sc),b))]) if max(0,a)<len(sc) else 0
    sect=[];dropuntil=-1
    for i in range(len(sc)):
        past=av(i-4,max(1,i));now=av(i,min(len(sc),i+2));future=av(i+1,min(len(sc),i+5))
        if now<max(.007,med*.35):s='Break';dropuntil=-1
        elif i>=5 and now>max(.025,upper*.8,past*1.65) and lo[i]>max(.006,past*.2):s='Drop';dropuntil=i+6
        elif i<=dropuntil and now>=max(.012,med*.65):s='Drop'
        elif i>2 and future>max(.018,now*1.25) and ch[min(i+1,len(sc)-1)]>=ch[max(0,i-1)]*.8:s='Build'
        else:s='Intro' if i<8 else 'Groove'
        sect.append(s)
    E=np.clip(e/max(.012,q(e,.92)),0,1);B=np.clip(l/max(.008,q(l,.92)),0,1);M=np.clip(m/max(.008,q(m,.92)),0,1);H=np.clip(h/max(.004,q(h,.92)),0,1)
    def avg(a,s,t):
        j=max(0,min(n-1,int(s/hop)));k=max(j+1,min(n,int(t/hop)));return np.mean(a[j:k])
    marks={0:'Intro'};last=0
    sec=lambda t:sect[max(0,min(len(sect)-1,int(t)))]
    for i,t in enumerate(beats):
        if t<2 or t>dur-1 or t-last<1.6:continue
        before,attack,after=avg(E,t-2.5,t-.06),avg(E,t,t+.24),avg(E,t,t+1.5)
        pb,ab,fb=avg(B,t-2.5,t-.06),avg(B,t,t+.24),avg(B,t,t+1.5)
        nxt=sec(t+.3);prev=marks[max(marks)]
        mb,ma=avg(M,t-2.5,t-.06),avg(M,t,t+1.5)
        hb,ha=avg(H,t-2.5,t-.06),avg(H,t,t+1.5)
        ob,oa=avg(onset,t-3,t-.06),avg(onset,t,t+2)
        novelty=.40*abs(after-before)+.30*abs(fb-pb)+.17*abs(ma-mb)+.13*abs(ha-hb)
        coarse=nxt=='Drop' or sec(t+1)=='Drop'
        original=attack>.35 and attack>before*1.35+.08 and after>.30 and ab>pb*1.2+.06 and fb>pb*1.1
        sustained=after>.25 and fb>.20 and fb>pb+.045 and (after>before+.045 or oa>ob+.025)
        structural=novelty>.09 and sustained and ab>pb+.04
        candidate=coarse and after>.22 and fb>.16 and (novelty>.05 or after>before+.025 or oa>ob+.018)
        loud=after>.42 or fb>.48
        arrived=attack>before+.065 or ab>pb+.085
        impact=prev!='Drop' and loud and arrived and (original or structural or candidate)
        if impact:
            build=beats[max(0,i-8)]
            if build>=last+1.6 and t-build>=1.6 and avg(E,build,t)>.10 and before<attack*.80:marks[build]='Build'
            marks[t]='Drop';last=t
        elif after<.10 and before>.22 and prev!='Break':marks[t]='Break';last=t
        elif nxt!=prev and nxt!='Drop' and sec(t+1.5)==nxt and (prev!='Drop' or (t-last>=period*8 and (after<before*.82 or fb<pb*.80 or after<.28))):marks[t]=nxt;last=t
    return 60/period,corr,np.array(beats),marks

# 64 s synthetic mix, beats at .5s, two loud bass-rich drops, a break.
t=np.arange(rate*64)/rate
beat=np.mod(t,.5)
amp=np.select([t<8,t<16,t<32,t<40,t<48,t<60],[.035,.10,.34,.018,.10,.38],.015)
# sustained base and strong discrete kick; phase begins exactly at 0
x=amp*(.34*np.sin(2*np.pi*80*t)+.18*np.sin(2*np.pi*700*t)+.85*np.exp(-beat*13)*np.sin(2*np.pi*65*t))
bpm,corr,beats,marks=calc((x*32767).astype(np.int16).astype(float)/32768)
print('BPM',bpm,'conf',corr,'beats',len(beats),'marks',marks)
assert abs(bpm-120)<5 and corr>.2
assert np.max(np.abs(beats/.5-np.round(beats/.5)))<.26
assert any(s=='Drop' and abs(t-16)<1.1 for t,s in marks.items()),marks
assert any(s=='Drop' and abs(t-48)<1.1 for t,s in marks.items()),marks
assert any(s=='Break' and 30<t<35 for t,s in marks.items()),marks
assert sum(s=='Drop' for s in marks.values())==2,marks
assert any(s=='Drop' and abs(t-16)<.3 for t,s in marks.items()) and any(s=='Drop' and abs(t-48)<.3 for t,s in marks.items()),marks
print('PASS: test numerico indipendente, 120 BPM + 2 drop alle posizioni esatte + break, senza falsi drop')
# Additional synthetic tempo variations, same musical structure.
for target in (100,128,150):
    pulse=np.mod(t,60/target)
    audio=amp*(.34*np.sin(2*np.pi*80*t)+.18*np.sin(2*np.pi*700*t)+.85*np.exp(-pulse*13)*np.sin(2*np.pi*65*t))
    est,c,grid,structure=calc((audio*32767).astype(np.int16).astype(float)/32768)
    drops=[k for k,v in structure.items() if v=='Drop']
    print('Tempo',target,'stimato',round(est,2),'drop',drops)
    assert abs(est-target)<3 and len(drops)==2 and abs(drops[0]-16)<.6 and abs(drops[1]-48)<.6
