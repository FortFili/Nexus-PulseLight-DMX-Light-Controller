"""Actual FFmpeg CLI regression and static wiring; not C# execution."""
from pathlib import Path
import hashlib, subprocess, tempfile, shutil, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
def src(name):return (root/name).read_text(encoding='utf-8-sig')
def check(ok,name):
    assert ok,name
    print('PASS',name)
q=src('PulseLight/MusicDesk.cs');p=src('Core/PreparationPolicy.cs');clock=src('PulseLight/PlayerConnection.cs');dec=src('Core/TrackPlan.cs');play=src('Core/ConcertPlayback.cs');look=src('Core/DropColorPlan.cs')
for x in [*root.rglob('*.csproj'),*root.rglob('*.xaml')]:ET.parse(x)
check(True,'project and XAML parse')
check('PreparationPolicy.Selector(supportsQueue,which)' in q and 'supportsQueue?"queued":legacySelector' in p,'stable track ID')
check('X-Pulse-Track-Id-B64' in src('Core/Model.cs'),'identity header validated')
check('downloadStates[id]="UNKNOWN"' in q and 'status is null or "UNKNOWN" or "DOWNLOADED"' in p,'unknown metadata allows authorized probe')
check('downloadStates.GetValueOrDefault(id)!="NOT_DOWNLOADED"' in q,'unknown does not request download')
check('Concat(requestingDownloads).Distinct().Count()' in q,'no duplicate busy count')
check('RecordPreparationError(id,preparingPhase' in q and 'Riprova preparazione' in q,'per-track phase/error and retry')
check('if(IsCurrent()&&!performances.ContainsKey(id))prepared[id]=plan;' in q,'retain completed analysis after compile failure')
check(q.index('if(!IsCurrent()||cts.IsCancellationRequested)return;')<q.index('prepared[id]=plan;performances[id]=performance;'),'revision guard before publishing')
check('sample!=lastSample' in clock and 'sampledMonotonicNs' in clock,'duplicate clock samples rejected')
check('transfer.CancelAfter(TimeSpan.FromSeconds(90))' in src('Core/Model.cs'),'HTTP body timeout')
check('"ftyp"u8' in dec and '"-enable_drefs"' in dec and 'File.Delete(temporary)' in dec,'seekable MP4 input and cleanup')
check('DropColorPlan.Render(currentCue' in play and 'DropColorLayouts' in src('Core/MusicDirector.cs') and 'cfg.Theme!=ColorTheme.Adaptive' in look,'opt-out and fixed-theme preservation')
check('f.Role!=FixtureRole.Independent' in look and 'f.Zone!=ZonePattern.Auto' in look and 'cfg.SceneFor(cue.Section)' in look,'explicit routing and scenes have priority')
check(all(s not in look for s in ['f.Intensity=','f.Pan=','f.Tilt=','f.Ring=']),'color-only additional layouts')
check('QueueStageTests.Run(Check,concert)' in src('Tests/Program.cs'),'C# tests wired to executable')
check(src('AVVIA-PULSELIGHT.ps1')==src('COMPILA-0293.ps1'),'both build entrypoints identical')
from verify_release import verify_base
check(verify_base()>0,'R5 release baseline preserved (explicit release changes only)')
assert shutil.which('ffmpeg'),'FFmpeg required'
start=['ffmpeg','-hide_banner','-loglevel','error','-nostdin']; end=['-map','0:a:0','-vn','-sn','-dn','-t','1201','-ac','1','-ar','12000','-f','s16le','pipe:1']
with tempfile.TemporaryDirectory() as d:
    for suffix,codec,extra in [('m4a','aac',[]),('m4a','aac',['-movflags','+faststart']),('webm','libopus',[]),('mp3','libmp3lame',[])]:
        path=Path(d)/('audio'+str(len(extra))+'.'+suffix)
        subprocess.run(start+['-f','lavfi','-i','sine=frequency=110:duration=18','-c:a',codec,'-b:a','192k']+extra+[str(path)],check=True)
        raw=path.read_bytes();seekable=raw[4:8]==b'ftyp'
        if seekable and not extra:
            assert raw.find(b'moov')>raw.find(b'mdat')
            old=subprocess.run(start+['-protocol_whitelist','pipe','-i','pipe:0']+end,input=raw,capture_output=True)
            print('BASELINE m4a tail-moov: bytes PCM',len(old.stdout),'exit',old.returncode)
        args=['-protocol_whitelist','file,pipe','-f','mov','-enable_drefs','0','-i',str(path)] if seekable else ['-protocol_whitelist','pipe','-i','pipe:0']
        out=subprocess.run(start+args+end,input=None if seekable else raw,capture_output=True)
        check(out.returncode==0 and abs(len(out.stdout)/24000-18)<.2,f'FFmpeg actual {suffix} {"faststart" if extra else "normal"}: {len(out.stdout)/24000:.3f}s PCM')
print('R3 independent checks completed')
