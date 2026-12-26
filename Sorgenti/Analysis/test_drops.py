"""Deterministic regression cases, no copyrighted recordings."""
import numpy as np
from analyze import find_drops, analyse
sr=12000

def audio(duration, windows, kick=True):
    t=np.arange(sr*duration)/sr
    y=.025*np.sin(2*np.pi*440*t)
    for start,end in windows:
        age=t-start
        active=(age>=0)&(t<end)
        pulse=(np.maximum(age,0)%0.5)<.14
        y+=active*(.23*np.sin(2*np.pi*75*t)+.18*pulse*np.sin(2*np.pi*95*t))
    if kick:
        y+=.24*((t>=5.23)&(t<5.29))*np.sin(2*np.pi*90*t)
    return y.astype(np.float32)

def detect(y):return find_drops(y,sr,[],[])
for name,windows,expected in [('off-grid',[(10.35,20)],[10.35]),('two drops',[(8.37,14),(21.19,30)],[8.37,21.19]),('isolated kick',[],[]),('steady bass',[(0,30)],[])]:
    y=audio(30,windows); actual=detect(y)
    print(name,actual,flush=True)
    assert len(actual)==len(expected) and all(abs(a-b)<=.12 for a,b in zip(actual,expected)), (name,actual,expected)
y=audio(24,[(10.35,24)])
report=analyse((y*32767).astype('<i2').tobytes(),sr)
assert report['Schema']==2 and any(abs(x-10.35)<=.12 for x in report['Drops'])
print('PASS: full PCM -> analysis JSON',report['Drops'])

# A timbre switch with no intentional amplitude rise: sustained bass replaces melody.
t=np.arange(sr*24)/sr
change=10.35
y=np.where(t<change,.24*np.sin(2*np.pi*880*t),.24*np.sin(2*np.pi*75*t)).astype(np.float32)
actual=detect(y)
print('equal-RMS bass substitution',actual,flush=True)
assert len(actual)==1 and abs(actual[0]-change)<=.12,actual
# The reverse switch is not a bass arrival.
y=np.where(t<change,.24*np.sin(2*np.pi*75*t),.24*np.sin(2*np.pi*880*t)).astype(np.float32)
assert detect(y)==[]
print('PASS: bass substitution and reverse rejection')
