"""Independent checks of wiring, XML and numerical equations; not a C# build."""
from pathlib import Path
import math, random, xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
count=0
def check(ok,label):
    global count
    assert ok,label
    count+=1
    print(f"PASS {count:02d}: {label}")
def src(name): return (p/name).read_text(encoding="utf-8-sig")
for f in list(p.rglob('*.csproj'))+list(p.rglob('*.xaml')): ET.parse(f)
check(True,"XML dei cinque progetti e dizionario WPF leggibile")
mem=src('PulseLight/DirectorMemory.cs');md=src('PulseLight/MusicDesk.cs');st=src('PulseLight/StrobeDesk.cs');hw=src('PulseLight/HardwareController.cs');ec=src('PulseLight/EffectConsole.cs');nav=src('PulseLight/WorkspaceNavigation.cs');core=src('Core/ConcertPlayback.cs');sp=src('Core/SpatialDirector.cs');live=src('PulseLight/LivePlayback.cs')
check('director-settings.json' in mem and 'File.Move(tmp,PreferencesPath,true)' in mem and 'preferencesTimer.Tick' in mem,"preferenze separate e salvataggio atomico periodico")
check('LoadDirectorPreferences();' in src('PulseLight/ConsoleWindow.cs') and 'RestoreLivePreferences();StartDirectorMemory()' in src('PulseLight/ConsoleWindow.cs'),"caricamento prima della UI, ripristino live dopo creazione")
check('PersistDirectorPreferences();studioWorkspace' in src('PulseLight/ConsoleWindow.cs'),"salvataggio in chiusura")
check('strobeArmed=false' in st and 'strobeEnabled.IsChecked=false' not in st,"stop non cancella preferenza strobo")
check('accentArmed=false' in src('PulseLight/AccentDesk.cs') and 'pulseArmed=false' in src('PulseLight/BeatPulseDesk.cs'),"preferenze accenti e pulse indipendenti dall’armo")
check('ArmMusicPreferences()' in md and 'MessageBoxResult.Yes' in mem and 'if(output!=null' in mem,"armo fisico esplicito, non riavvio automatico")
check('allowMotion=false' in hw and 'allowMotion=false' in md and 'scoreMotionToggle.IsChecked=false' not in md,"stop movimento senza cancellare preferenze")
check('blackout||bridgeActive||bridgeResume>=0||!strobeArmed' in st and 'ClockFresh()' in st,"gate strobo blackout, bridge e clock")
check('MusicSettings' in nav and '("Strobo","Strobo e flash")' not in nav and '("Coreografie"' not in nav,"navigazione centralizzata, editor manuale non esposto")
check('Content=Ui.Card(Ui.Stack(selection,inspector))' in ec and 'StartManualStrobe(ScopeIds())' in ec,"controlli diretti e strobo nello stesso banco FX")
check(all('Preset.'+x in ec for x in ['RelaySingle','PairExchange','CenterBloom','WhiteWash','WarmSweep','HeadAnswer']),"sei preset nuovi esposti")
check('SpatialDirector.Render(score,fixtures' in core and 'if(!show.Music.SpatialDirector)ApplyChoreoMusic' in live,"nuovo compositore connesso alla timeline reale")
check('byte White=0' in core and 'Byte(white[j])' in core and 'Lerp(a.White,b.White)' in core and 'k.White:0' in core and 'f.White*Math.Clamp(f.WhiteGain' in src('Core/Lighting.cs'),"catena canale W fino a DMX")
check('lastMotionPosition' in live and 'Math.Clamp(motionStep,1,2)' in core and 'Math.Clamp(targetP-priorPan[j],-2,2)' in sp,"limiti per playback e seek")
check('DarkInputs.xaml' in src('PulseLight/Program.cs') and 'PART_Popup' in src('PulseLight/DarkInputs.xaml'),"tema campi WPF collegato")
check('director-settings.json' in src('AVVIA-PULSELIGHT.ps1') and 'backup-$stamp' in src('AVVIA-PULSELIGHT.ps1'),"backup show e preferenze prima dell’avvio")
# Numerical checks, independent reimplementation of the handover and bounded trajectory.
rng=random.Random(22)
def smooth(x):
    x=max(0,min(1,x));return x*x*(3-2*x)
for _ in range(5000):
    n=rng.randrange(1,8);beat=rng.random()*600;q=beat/2;k=math.floor(q);u=smooth(q-k)
    levels=[(1-u if i==k%n else 0)+(u if i==(k+1)%n else 0) for i in range(n)]
    assert all(0<=v<=1 for v in levels) and abs(sum(levels)-1)<1e-10 and sum(v>0 for v in levels)<=min(2,n)
check(True,"5000 casi indipendenti: staffetta con passaggio complementare")
for _ in range(5000):
    center=rng.randrange(101);prior=rng.randrange(101);gain=rng.uniform(0,20);phase=rng.uniform(-100,100)
    target=round(max(0,min(100,center+gain*math.sin(phase))));result=prior+max(-2,min(2,target-prior))
    assert 0<=result<=100 and abs(result-prior)<=2
check(True,"5000 casi indipendenti: movimento in range e passo <=2")
for _ in range(5000):
    amp=rng.uniform(0,20);p=math.sin(rng.uniform(-100,100));a=round(50+amp*p);b=round(50-amp*p)
    assert a+b==100
check(True,"5000 casi indipendenti: specularità con centri uguali")
print(f"{count}/{count} controlli indipendenti superati. NON è un collaudo C#/WPF/DMX.")
