"""Independent numerical/static checks, not a C# build or hardware test."""
from pathlib import Path
from math import cos, sin, tau, isfinite
import random, re, xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
checks=0
def check(ok,label):
    global checks
    assert ok,label
    checks+=1; print('PASS',label)
def src(f):return (p/f).read_text()
for f in p.rglob('*.csproj'): ET.parse(f)
check(True,'3 progetti XML leggibili')
# Important wiring checks (not a semantic compiler).
check('ShowTransition.Hold(show.Fixtures' in src('PulseLight/MusicDesk.cs') and 'BeginResume();' in src('PulseLight/Program.cs') and 'BlendResume();' in src('PulseLight/Program.cs'),'bridge collegato al ciclo musicale')
check('previousTrack!=currentTrackId' in src('PulseLight/Program.cs'),'cambio ID brano riconosciuto anche a stream uguale')
check('bridgeActive||bridgeResume>=0' in src('PulseLight/StrobeDesk.cs'),'overlay strobo sospeso durante bridge e crossfade')
check('StopMusicSafely("CLOCK PERSO' in src('PulseLight/Program.cs') and 'Key.Escape' in src('PulseLight/Program.cs'),'clock perso ed ESC restano STOP')
check('data[a+9]=DisabledLaserOutput.Instance.SafeChannelValue' in src('Core/Lighting.cs') and 'public byte SafeChannelValue=>0;' in src('Core/LaserPreview.cs') and 'public bool IsEnabled=>false;' in src('Core/LaserPreview.cs'),'adapter laser senza uscita fisica')
check('LaserVisual,()=>laserPreview.Color' in src('PulseLight/Program.cs') and 'laser(f)' in src('PulseLight/FixtureArt.cs'),'laser collegato soltanto al disegno del palco')
check('data[a+12]=0;' in src('Core/Lighting.cs'),'reset hardware riservato resta zero')
check('ShortcutMap.Validate(this)' in src('Core/Model.cs') and 'DispatchShortcut(k)' in src('PulseLight/Program.cs'),'validazione e dispatch shortcut collegati')
check('Keyboard.FocusedElement is' in src('PulseLight/Program.cs') and 'e.IsRepeat' in src('PulseLight/Program.cs'),'tasti non intercettati durante editing e autorepeat')
check('RefreshStrobeGroups();' in src('PulseLight/RoutingDesk.cs') and 'StrobeTarget.Selection or StrobeTarget.Group' in src('Core/StrobeTrack.cs'),'routing strobo gruppo collegato')
check('PhraseDirector.Choose(section,features' in src('Core/ConcertScore.cs') and 'ZoneComposer.Apply(f.Zone' in src('Core/ConcertScore.cs'),'composizione per feature e zona collegata')
check('rig.Music.Copy()' in src('Core/ConcertPlayback.cs') and 'rig.Scenes,orderedPars' in src('Core/ConcertPlayback.cs'),'compilazione senza mutare master, PAR ordinati una volta')
check('dotnet' in src('AVVIA-PULSELIGHT.ps1') and src('AVVIA-PULSELIGHT.ps1').index("'Tests\\Tests.csproj'")<src('AVVIA-PULSELIGHT.ps1').index("'PulseLight\\PulseLight.csproj'"),'test C# prima di build e avvio')
check('MotionVelocity' in src('Core/MusicDirector.cs') and 'cfg.MotionVelocity' in src('Core/ConcertScore.cs'),'velocità motore impostabile nella precomposizione')
check('new UniformGrid{Columns=3' in src('PulseLight/EffectConsole.cs') and '"Palco","Laser","DMX"' in src('PulseLight/EffectConsole.cs'),'9 schede su griglia simmetrica')
# Independent equations over deterministic random cases.
r=random.Random(12)
for _ in range(1000):
    level,mix,bass,mid,high,energy=[r.random() for _ in range(6)]; beat=r.uniform(0,100);slot=r.randrange(7);group=r.randrange(2)
    w=.5+.5*cos(tau*(beat/8-slot/7))
    vals=[(level,mix),(.3+.35*energy,.25+.5*mix),(level*(.4+.6*w),w),(level*(.55+.45*(w if group==0 else 1-w)),1-mix),(level*(.25+.75*w**3),mix),(level*(.45+.55*high),mix)]
    assert all(0<=v<=1 for pair in vals for v in pair)
check(True,'1000 combinazioni numeriche pattern zone: livello e colore normalizzati')
for master in range(101):
    for gain in (0,1,25,60,100):
        for ambient in (0,1,35,100):
            lim=round(master*gain/100);a=max(1,round(lim*ambient/100)) if ambient>0 and lim>0 else 0
            assert 0<=a<=lim
check(True,'2020 combinazioni master/gain/living: nessuna eccedenza, zero rispettato')
for start in (0,1,30,100):
    for end in (0,1,30,100):
        for n in range(101):
            t=n/100;t=t*t*(3-2*t);y=start+(end-start)*t
            assert min(start,end)-1e-10<=y<=max(start,end)+1e-10
check(True,'1616 interpolazioni crossfade: continuità e nessun overshoot')
for _ in range(1000):
    angle=r.uniform(-20,20);pace=r.uniform(.5,2);delta=sin(angle*pace)-sin(angle);motion=max(-1,min(1,r.uniform(-1,1)+.35*delta));amp=r.uniform(0,20)
    a=round(50+amp*motion);b=round(50-amp*motion)
    assert a+b==100 and 30<=a<=70 and 30<=b<=70
check(True,'1000 posizioni coordinate: specularità e ampiezza entro limiti')
print(f'{checks}/{checks} verifiche indipendenti PASS (non compilazione C#)')
