"""Independent numerical checks of the documented 1.9 equations, not execution of C#."""
from math import floor, isfinite

def ease(x):
    x=max(0,min(1,x));return x*x*(3-2*x)

def ribbon(beat,index,count,reverse=False):
    if reverse:index=count-1-index
    q=(beat%8)/8*(count+3);step=floor(q);t=ease(q-step)
    def state(s):return 0 if s==0 or s>=count+3 else int(s==count+2 or s in (index+1,index+2))
    return state(step)*(1-t)+state(step+1)*t

def level(bank,lead,p,f,banks):
    if len(banks)<=1:return 1
    p=ease((p-.25)/.50)*(len(banks)-1);i=min(len(banks)-2,floor(p));mix=p-i
    a=banks[(lead+i)%len(banks)];b=banks[(lead+i+1)%len(banks)]
    return f+(1-f)*(1-mix if bank==a else mix if bank==b else 0)

samples=0
for banks in ((0,1),(0,2),(1,2),(0,1,2)):
    for lead in range(6):
        for i in range(1001):
            v=[level(b,lead,i/1000,.2,banks) for b in banks]
            assert all(.2-1e-10<=x<=1+1e-10 for x in v)
            assert abs(sum(v)-(1+.2*(len(banks)-1)))<1e-9
            samples+=1
print(f'Group handover model: {samples} checks passed')
samples=0
for count in range(1,8):
    for i in range(8001):
        t=i/1000
        for index in range(count):
            x=ribbon(t,index,count)
            assert 0<=x<=1
            assert abs(x-ribbon(t,count-index-1,count,True))<1e-12
            if i>0:assert abs(x-ribbon((i-1)/1000,index,count))<.003
            samples+=1
    assert all(ribbon(0,i,count)==ribbon(8,i,count)==0 for i in range(count))
    assert all(abs(ribbon(8*(count+2)/(count+3),i,count)-1)<1e-9 for i in range(count))
print(f'PAR Ribbon model: {samples} checks passed')
