"""Independent numerical check of the filter proportions and new smooth patterns.
Not a substitute for compiling the C# source. No physical output."""
import numpy as np
from scipy.signal import lfilter
r=12000

def share(hz):
    t=np.arange(r)/r
    x=.24*np.sin(2*np.pi*hz*t)
    a=1-np.exp(-2*np.pi*150/r);b=1-np.exp(-2*np.pi*2000/r)
    low=lfilter([a],[1,a-1],x);low2=lfilter([b],[1,b-1],x)
    powers=np.mean(np.array([low,low2-low,x-low2])[:,r//2:]**2,axis=1)
    return powers[0]/powers.sum()
assert share(75)>.57 and share(880)<.20
print(f'PASS filter proxy: 75 Hz {share(75):.4f}, 880 Hz {share(880):.4f}')

def s(t):
    t=np.clip(t,0,1);return t*t*(3-2*t)
count=0
clock=np.arange(0,40,.05)
for n in range(2,8):
    for i in range(n):
        d=abs(i-(n-1)/2);md=(n-1)/2
        for y in (.35+.65*s(.5+.5*np.cos(2*np.pi*(clock/4-i/n))),
                  .2+.8*s(.5+.5*np.cos(2*np.pi*clock/4+(i//2)*np.pi)),
                  s(1-np.abs(d-md*s(.5+.5*np.cos(2*np.pi*clock/8)))/1.4),
                  .45+.55*s(.5+.5*np.cos(2*np.pi*clock/4+i*np.pi/2))):
            assert np.all(np.isfinite(y)) and np.min(y)>=0 and np.max(y)<=1+1e-12
            count+=len(y)
print(f'PASS {count} independent numerical envelope values')
