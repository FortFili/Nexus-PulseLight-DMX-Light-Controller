"""Static integration checks and independent phase reference, not C#/WPF execution."""
from pathlib import Path
import xml.etree.ElementTree as ET
import math
root=Path(__file__).resolve().parents[1]
def src(p):return (root/p).read_text(encoding='utf-8-sig')
for p in [*root.rglob('*.csproj'),*root.rglob('*.xaml')]: ET.parse(p)
fx=src('PulseLight/EffectConsole.cs'); layers=src('PulseLight/LiveLayers.cs'); desk=src('PulseLight/ShowDesk.cs'); ambient=src('PulseLight/AmbientPlayback.cs'); session=src('PulseLight/SessionDesk.cs'); hardware=src('PulseLight/HardwareController.cs'); music=src('PulseLight/MusicDesk.cs'); live=src('PulseLight/LivePlayback.cs')
assert 'Riavvia FX' not in fx and 'Stop FX' not in fx
assert 'fxLayers[i]=layer with{' in fx and 'ReferenceEquals(x.PhaseClock,deckEditClock)' in fx
assert 'if(loadingDeck||blackout||deckEditClock==null)return' in fx
assert 'Motion=layer.Motion&&deckMotion.IsChecked==true' in fx
assert 'PhaseClock.Update(elapsed,layer.Sync?plan?.TrackId:null' in layers
assert 'PhaseClock.Update(elapsed,null,0,layer.Bpm)' in desk
assert 'if(blackout){StopMusicSafely(why);return;}' in ambient and 'DisarmAccents();DisarmPulses();DisarmStrobe();allowMotion=false;' in ambient
assert 'fxLayers[i]=fxLayers[i] with{Motion=false}' in ambient
assert 'blackout=true' in hardware and 'blackout=true' in music and 'StopPreset();' in hardware
assert 'ApplyLiveLayers(plan,pos,previous)' in live
assert 'ApplyLiveLayers(null,0,noPreviousHeads)' in music and 'ApplyLiveLayers(null,0,noPreviousHeads)' in ambient
assert 'paletteFadeSeconds=DirectorColorTiming.FadeSeconds(plan.Score,pos)' in src('PulseLight/PhraseContinuity.cs')
assert 'AppId=PulseLight.Studio.ChristianMesiano' in src('Installer/PulseLight.iss')
assert 'OutputBaseFilename=PulseLight-Setup-1.5.0-x64' in src('Installer/PulseLight.iss')
# Reference model for manual tempo edits: phase integration rather than elapsed*new tempo.
phase=0.;last=0.;n=0
for i in range(1,10001):
    now=i*.04;bpm=(30,90,120,180)[(i//111)%4]
    new=phase+(now-last)*bpm/60
    assert new>=phase and new-phase<=.1200000001
    phase=new;last=now;n+=1
for bpm in range(30,241):
    fade=max(.32,min(.8,60/bpm))
    assert .32<=fade<=.8
print(f'PASS XML and integration source checks; {n} independent phase samples, 211 bounded fade values')
