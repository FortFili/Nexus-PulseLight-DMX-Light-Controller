"""Independent numerical model + integration checks; does not execute C# or DMX."""
from pathlib import Path
import random, math, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
def src(p):return (root/p).read_text(encoding='utf-8-sig')
class Clock:
    def __init__(self):self.ready=False;self.t=self.p=self.speed=self.correction=0
    def position(self,now):
        if not self.ready:return 0
        dt=max(0,min(.4,now-self.t))
        applied=math.copysign(min(abs(self.correction),dt*self.speed*.2),self.correction)
        return max(0,self.p+dt*self.speed+applied)
    def observe(self,t,p,s,rtt=0):
        observed=p+min(rtt/2,.05)*s;predicted=self.position(t);err=observed-predicted
        jump=self.ready and (t-self.t>.4 or abs(err)>.25*max(1,s))
        reset=not self.ready or jump or s==0 or self.speed==0 or abs(s-self.speed)>.01
        self.t,self.p,self.speed,self.correction=t,observed if reset else predicted,s,0 if reset else err;self.ready=True
        return jump
n=0
for speed in (.25,.5,1,1.5,2,4):
    for seed in range(10):
        rand=random.Random(seed);c=Clock();c.observe(0,0,speed);last=0
        for i in range(1,2001):
            t=i*.035;p=max(0,t*speed+(rand.random()-.5)*.045*speed)
            assert not c.observe(t,p,speed)
            current=c.position(t);assert current>=last-1e-10
            assert abs(current-t*speed)<.06*speed
            last=current;n+=1
        assert c.observe(71,20,speed);assert abs(c.position(71)-20)<1e-10
        c.observe(71.1,20,0);assert c.position(71.4)==20
print(f'PASS {n} synthetic timecode samples across 6 playback speeds, seek and pause (independent model)')
for p in [*root.rglob('*.csproj'),*root.rglob('*.xaml')]:ET.parse(p)
clock=src('Core/PlaybackClock.cs');desk=src('PulseLight/MusicDesk.cs');player=src('PulseLight/PlayerConnection.cs');install=src('Installer/PulseLight.iss')
assert 'Math.Min(Math.Abs(correction),elapsed*speed*.2)' in clock
assert 'MaxAge = .65' in clock and 'MaxPrediction = .4' in clock
assert 'sample!=lastSample' in player and 'if(jump&&auto)HoldScore' in player
assert 'ResetMusicInput();if(auto)HoldScore' in player
assert 'playbackClock.Reset()' in desk and 'playbackClock.Position(ClockSeconds())+show.Music.SyncOffsetMs' in desk
assert 'upcoming.FindIndex(x=>x.Id==nextTrackId)' in desk and 'upcoming.Insert(0,added)' in desk
assert 'PlaybackClockTests.Run(Check,concert)' in src('Tests/Program.cs')
assert 'TempoReadout.LocalBpm' in desk and 'TempoReadout.LocalBpm' in src('PulseLight/LivePlayback.cs')
assert 'AppId=PulseLight.Studio.ChristianMesiano' in install and 'AppMutex=PulseLight.Studio' in install
assert 'OutputBaseFilename=PulseLight-Setup-1.1.0-x64' in install
assert '[UninstallDelete]' not in install and '[InstallDelete]' not in install
print('PASS clock/queue/tempo wiring, XML, installer identity and data preservation')
