"""Independent numerical reference and static integration checks, not execution of C#."""
from pathlib import Path
import math, random, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
def text(p): return (root/p).read_text(encoding='utf-8-sig')
def accept(age,rtt,ui):return all(math.isfinite(x) and x>=0 for x in (age,rtt,ui)) and age+rtt*.5+ui<=250
assert accept(20,10,5) and not accept(251,0,0) and not accept(220,40,15)
assert not accept(float('nan'),0,0) and not accept(-1,0,0)
r=random.Random(17); n=0; rejected=0; worst=0
for speed in (.5,1,1.5,2):
 for i in range(1,2501):
  age=r.uniform(0,20);rtt=r.uniform(1,15);ui=r.uniform(0,20)
  if i%73==0:age=300
  if not accept(age,rtt,ui):rejected+=1;continue
  # model server sample and asymmetric LAN delay, without comparing clock epochs
  up=rtt*.5+r.uniform(-.3,.3);down=rtt-up
  t=i*.035; pos=(t-age/1000)*speed
  estimate=pos+speed*(age+rtt*.5+ui)/1000
  actual=(t+(down+ui)/1000)*speed
  worst=max(worst,abs(estimate-actual));n+=1
assert worst<.001 and rejected==136
for p in [*root.rglob('*.csproj'),*root.rglob('*.xaml')]:ET.parse(p)
player=text('PulseLight/PlayerConnection.cs'); model=text('Core/Model.cs'); live=text('PulseLight/LivePlayback.cs'); session=text('PulseLight/SessionDesk.cs'); music=text('PulseLight/MusicDesk.cs'); strobe=text('PulseLight/StrobeDesk.cs')
assert 'active.TimedState(ct)' in player and 'ConfigureAwait(false)' in model
assert 'if(!TimecodeQuality.Accept' in player and 'rejectedClockSamples++;await Task.Delay(20,ct);continue;' in player
assert 'throw new InvalidDataException("Timecode scaduto")' not in player
assert 'stream!=id' not in player and 'sk!=seek' in player
assert 'stateStamp=receivedStamp-(long)' in player
assert '>=250' in player and '>=100' in player
assert 'RenderLiveTick();' in live and live.index('RenderLiveTick();')<live.index('AdvanceMusic();')
assert 'if(!ClockFresh()){StopSourceToAmbient' in live
assert 'if(!preferred())setPreferred(true);apply(true)' in session and 'MessageBoxResult.Yes' in session
assert 'if(blackout)' in session and 'DisarmStrobe()' in strobe
assert 'show.Music.AdaptivePhraseFade?' in text('PulseLight/PhraseContinuity.cs')
assert 'AppId=PulseLight.Studio.ChristianMesiano' in text('Installer/PulseLight.iss')
assert 'OutputBaseFilename=PulseLight-Setup-1.7.0-x64' in text('Installer/PulseLight.iss')
assert '[UninstallDelete]' not in text('Installer/PulseLight.iss')
assert 'TimecodeQuality.Accept' in text('Tests/PlaybackClockTests.cs')
print(f'PASS {n} accepted reference samples, {rejected} stale discarded; max modeled RTT asymmetry error {worst*1000:.3f} ms (not measured latency). XML and static integration checks passed.')
