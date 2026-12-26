"""Independent numerical oracle + integration source checks. Not a C# execution."""
from pathlib import Path
import math,re
root=Path(__file__).resolve().parents[1]
def smooth(x):
    x=max(0,min(1,x));return x*x*(3-2*x)
def weight(m,i,n,b):
    if n<=1:return .55+.45*smooth(.5+.5*math.cos(b*math.tau/4))
    c=b/4; k=math.floor(c); f=smooth((c-k-.65)/.35)
    step=lambda x:int(i==x%n); relay=lambda a,z:step(a)*(1-f)+step(z)*f
    distance=abs(i-(n-1)/2); md=(n-1)/2
    breath=.23+.47*smooth(.5+.5*math.cos(b*math.pi/4-i*.8))
    pair=lambda k:int((i//2-k)%((n+1)//2)==0); alt=lambda k:int((i-k)%2==0)
    return [relay(k,k+1),pair(k)*(1-f)+pair(k+1)*f,alt(k)*(1-f)+alt(k+1)*f,smooth(1-abs(distance-md*(.5+.5*math.cos(b*math.pi/8)))/1.1),step(k)*.98+step(k+(1 if n==2 else 2))*breath,max(0,math.cos(b*math.pi/4-i*math.tau/n)),relay(-k,-k-1),0 if i==k%n else breath,smooth(.5+.5*math.cos(b*math.pi/4-i*.9))*.75,.75+.25*smooth(.5+.5*math.cos(b*math.pi/4))][m]
count=0
for n in range(2,8):
 for m in range(10):
  for i in range(n):
   for tick in range(320):
    assert 0<=weight(m,i,n,tick/10)<=1.00000000001
    count+=1
assert [weight(0,i,5,0) for i in range(5)]==[1,0,0,0,0]
assert [weight(0,i,5,4) for i in range(5)]==[0,1,0,0,0]
assert [weight(1,i,5,0) for i in range(5)]==[1,1,0,0,0]
assert [weight(2,i,5,4) for i in range(5)]==[0,1,0,1,0]
a=[weight(4,i,5,0) for i in range(5)];assert a[0]==.98 and 0<a[2]<1 and sum(x==0 for x in a)==3
src=(root/'Core/CinematicLayers.cs').read_text();palette=re.findall(r'\["(#[A-F0-9]{6})","(#[A-F0-9]{6})"\]',src)
assert len(palette)==12 and len({palette[i*5%12][i//3%2] for i in range(12)})>=10
assert 'CinematicLayers.Render' in (root/'Core/ConcertPlayback.cs').read_text()
assert 'preserveDark' in (root/'Core/ConcertPlayback.cs').read_text()
q=(root/'PulseLight/MusicDesk.cs').read_text();assert 'Take(show.Music.PreparationDepth)' in q and 'RetryReady(id)' in q and 'WantedId(id)' in q
assert 'ReadUpcoming(r,n)' in (root/'PulseLight/PlayerConnection.cs').read_text()
assert 'PreparationDepth is >=0 and <=4' in (root/'Core/MusicDirector.cs').read_text()
print(f'PASS: {count} numerical reference cases; 12 palette pairs; queue/source wiring checks. C# build NOT executed.')
