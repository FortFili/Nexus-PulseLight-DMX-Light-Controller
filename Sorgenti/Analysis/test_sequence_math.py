"""Independent numerical oracle, not the C# implementation."""
from math import floor
def weight(i,n,t,reverse):
    if n<=1:return 1
    clock=max(0,t)/4;slot=floor(clock);v=min(1,max(0,(clock-slot-.65)/.35));b=v*v*(3-2*v)
    a=((n-1-slot) if reverse else slot)%n;c=((n-2-slot) if reverse else slot+1)%n
    return (1-b if i==a else 0)+(b if i==c else 0)
for n in range(2,8):
    for rev in (False,True):
        assert all(weight(i,n,4*j,rev)==(1 if i==(n-1-j if rev else j) else 0) for i in range(n) for j in range(n))
        assert all(abs(sum(weight(i,n,t/10,rev) for i in range(n))-1)<1e-9 and sum(weight(i,n,t/10,rev)>0 for i in range(n))<=2 for t in range(800))
print("PASS 24 independent sequence checks")
