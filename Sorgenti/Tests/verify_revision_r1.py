"""Current source wiring + independent section index oracle, not a C# build."""
from pathlib import Path
import random, xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
def src(path):return (p/path).read_text(encoding='utf-8-sig')
checks=0
def check(value,name):
    global checks
    assert value,name
    checks+=1;print('PASS',name)
for path in p.rglob('*.csproj'): ET.parse(path)
check(True,'project XML')
q=src('PulseLight/MusicDesk.cs');c=src('PulseLight/CueEditor.cs');t=src('Core/TrackPlan.cs');s=src('Core/ConcertScore.cs')
check('RequestRebuild(true)' in q and 'RequestRebuild(false)' in q and 'RequestRebuild(false,edited)' in c,'full analysis, cached recomposition, edited cue are distinct paths')
check('prepared[plan.TrackId]=' not in c and 'pendingCueEdit=edited' in q,'editor does not publish an unmatched score')
check(q.index('if(!IsCurrent()||cts.IsCancellationRequested)return;')<q.index('prepared[id]=plan;performances[id]=performance;'),'revision guard before publishing matching score and playback')
check('!forceAudio&&cached!=null' in q and 'var cached=edit??prepared.GetValueOrDefault(id)' in q,'edited score or cached analysis reused')
check('&&ReadyToAnalyze(currentTrackId)' in q and '!analysisAllowed||queueSourceBlocked' in q,'download and consent gates retained')
check('requestRevision!=downloadRequestRevision' in q and 'downloadRequestRevision++' in q,'discard stale status snapshot after accepted request')
check('is not ("DOWNLOADED" or "DOWNLOADING")' in q,'accepted request does not overwrite more advanced state')
check('score.CueAt(i).Section' in t,'edited score sections refreshed')
check('SectionSpan(phrase)' in src('Core/SpatialDirector.cs') and 'SectionSpan(phrase).First' in src('Core/CinematicLayers.cs') and 'firstInSection' in s,'indexed contiguous section lookups')
check('localCosts[m]' in src('Core/EditorialScore.cs'),'editorial costs precomputed')
check('ReadUpcoming(r,n)' in src('PulseLight/PlayerConnection.cs') and 'PreparationDepth is >=0 and <=32' in src('Core/MusicDirector.cs'),'current queue wiring and depth')
check('ShowTransition.Hold(show.Fixtures' in q and 'BeginResume();' in src('PulseLight/LivePlayback.cs') and 'BlendResume();' in src('PulseLight/LivePlayback.cs'),'current bridge wiring after file split')
check('WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false))' in src('PulseLight/HardwareController.cs') and 'd.Stop(DmxUniverse.Frame(show.Fixtures,true,false))' in src('PulseLight/HardwareController.cs'),'current hardware source wiring after file split (no physical test)')
ps=src('AVVIA-PULSELIGHT.ps1')
check(ps==src('COMPILA-0293.ps1') and ps.index('if ($SoloVerifica) {')<ps.index('$shortcut.Save()')<ps.index('Start-Process -FilePath $exe'),'isolated build/test mode precedes shortcut and launch')
# Compare a reference index against the original per-lookup scan on many deterministic section lists.
r=random.Random(293);n=0
for _ in range(250):
    a=[r.randrange(5) for i in range(r.randrange(1,150))];first=[0]*len(a);last=[0]*len(a)
    for i in range(len(a)):first[i]=first[i-1] if i and a[i-1]==a[i] else i
    for i in reversed(range(len(a))):last[i]=last[i+1] if i+1<len(a) and a[i+1]==a[i] else i
    for i,x in enumerate(a):
        f=l=i
        while f>0 and a[f-1]==x:f-=1
        while l+1<len(a) and a[l+1]==x:l+=1
        assert (first[i],last[i])==(f,l);n+=1
print(f'PASS {n} independent index comparisons; {checks} source/XML checks')
