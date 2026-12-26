"""Independent numerical references, not C# or DMX execution."""
import math
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def smooth(x):
    x=max(0,min(1,x));return x*x*(3-2*x)
def level(group,lead,p,floor):
    mix=smooth((p-.25)/.50)
    return floor+(1-floor)*(1-mix if group==lead else mix)
count=0
for lead in (0,1):
    for floor in (0,.15,.25,.3,.4,1):
        prev_a,prev_b=1,floor
        for i in range(1001):
            a,b=level(lead,lead,i/1000,floor),level(1-lead,lead,i/1000,floor)
            assert floor-1e-12<=a<=1+1e-12 and floor-1e-12<=b<=1+1e-12
            assert a<=prev_a+1e-12 and b>=prev_b-1e-12
            assert math.isclose(a+b,1+floor,abs_tol=1e-12)
            prev_a,prev_b=a,b;count+=1
        assert math.isclose(prev_a,floor) and math.isclose(prev_b,1)
print(f'PASS independent continuous group transfer: {count} samples')
# Independent three-bank reference for the physical A/B/C group transfer added
# in PulseLight 1.9. StageComposition.BankLevel, unlike legacy GroupLevel,
# selects the physical bank and must not collapse group C into binary parity.
def bank_level(bank, lead, progress, floor, banks):
    if len(banks)<=1:
        return 1.0
    transfer=smooth((progress-.25)/.50)
    if len(banks)==2 and banks==[0,1]:
        selected=lead%2
        return floor+(1-floor)*(1-transfer if bank==selected else transfer)
    position=transfer*(len(banks)-1)
    index=min(len(banks)-2,int(math.floor(position)))
    mix=position-index
    start=lead%len(banks)
    first=banks[(start+index)%len(banks)]
    second=banks[(start+index+1)%len(banks)]
    return floor+(1-floor)*(1-mix if bank==first else mix if bank==second else 0)

samples=0
for banks in ([0], [0,1], [1,2], [0,2], [0,1,2]):
    for lead in range(6):
        for floor in (0.0, .15, .30, 1.0):
            for i in range(1001):
                values=[bank_level(bank, lead, i/1000, floor, banks) for bank in banks]
                assert all(floor-1e-12<=v<=1+1e-12 for v in values)
                expected=1+floor*(len(banks)-1)
                assert math.isclose(sum(values),expected,abs_tol=1e-10)
                samples+=1
            if len(banks)>1:
                assert math.isclose(bank_level(banks[lead%len(banks)],lead,0,floor,banks),1,abs_tol=1e-12)
                assert math.isclose(bank_level(banks[(lead+len(banks)-1)%len(banks)],lead,1,floor,banks),1,abs_tol=1e-12)
print(f'PASS independent physical-bank transitions: {samples} samples')

# Integration source checks, not compile tests or physical DMX tests.
s=(root/'Core/ConcertPlayback.cs').read_text()
g=(root/'Core/StageComposition.cs').read_text()
st=(root/'Core/StrobeTrack.cs').read_text()
ui=(root/'Core/StrobeRouting.cs').read_text()
rig=(root/'Core/ShowEffects.cs').read_text()
assert 'StageComposition.Render(stageCues[currentCue.Phrase]' in s
# In 1.9, Phase(f) deliberately returns only 0/1 for legacy alternation;
# Bank(f) returns 0/1/2 and must drive actual A/B/C PAR choreography.
assert 'int bank=RigGroups.Bank(f)' in g
assert 'var parBanks=RigGroups.Banks(pars)' in g and 'var headBanks=RigGroups.Banks(heads)' in g
assert 'BankLevel(bank,stage.LeadGroup' in g
assert 'ColorThemes.Apply(f,theme.Theme,bank+' in g
assert 'f.Group==2 ? 2 : Phase(f,alternate)' in rig
assert 'RigGroups.Phase(f)' not in g
assert 'Math.Min(previous.Count,targets.Length)' in st and 'PhysicalGroupCommands' in ui
assert 'DmxUniverse' not in g and 'StrobeValue' not in g
print('PASS source integration: 9 checks (A/B/C routing, color, legacy strobe isolation)')
