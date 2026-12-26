"""Prepared choreography and live fallback for binary relay fixtures. Fog events are separate from light masks."""
from dataclasses import dataclass
from bisect import bisect_left,bisect_right
import base64
import math
import os
import shutil
import subprocess
import tempfile
import time
import numpy as np
from .audio import Analyzer
from .pulse_client import PulseClient

ONSET_LATENCY=.022
STYLES=('Automatico','Melodico','Ritmico','Dinamico','Speculare','Minimal')
MOTIFS=('Giro singolo','Rimbalzo','Specchio','Alternanza','Onda','Accento','Respiro','Blackout','Incrocio','Diagonali','Coppie esterne','Salita','Discesa','Scintille','Incontro','Ventaglio','Staffetta','Terzine','Contrappunto','Cassoni in sequenza',
        'Due cassoni','Tre coppie','Parete di luce','Apertura larga','Taglio laterale','Cascata larga','Risposta mobile')

def motif(name,k):
    k=max(0,int(k))
    return {'Giro singolo':1<<(k%6),'Rimbalzo':1<<(5-abs(k%10-5)),
            'Specchio':(33,18,12)[k%3],'Alternanza':(21,42)[k%2],
            'Onda':(1<<(k%6))|(1<<((k+1)%6)),'Accento':(9,18,36)[k%3],
            'Respiro':(1,0,2,0,4,0,8,0,16,0,32,0)[k%12],'Blackout':0,'Incrocio':(1,32,2,16,4,8)[k%6],
            'Diagonali':(9,18,36,18)[k%4],'Coppie esterne':(33,12,18)[k%3],
            'Salita':(1,2,4,8,16,32)[k%6],'Discesa':(32,16,8,4,2,1)[k%6],
            'Scintille':(2,16,1,8,32,4)[k%6],'Incontro':(33,18,12,4,8)[k%5],
            'Ventaglio':(12,30,51,33)[k%4], 'Staffetta':(1,8,2,16,4,32)[k%6],
            'Terzine':(7,56,21,42)[k%4], 'Contrappunto':(9,34,20,36,17,10)[k%6], 'Cassoni in sequenza':(3,12,48)[k%3],
            # Wide looks for six binary fixtures. Never include CH7/CH8.
            'Due cassoni':(15,60,51,60,15,51)[k%6],
            'Tre coppie':(3,15,63,60,48,51)[k%6],
            'Parete di luce':(63,51,63,60,63,15)[k%6],
            'Apertura larga':(12,30,63,51)[k%4],
            'Taglio laterale':(7,31,56,62,28,14)[k%6],
            'Cascata larga':(3,15,63,60,48,51)[k%6],
            'Risposta mobile':(15,51,60,63)[k%4]}[name]

def choose(style, section, phrase):
    if section=='Silenzio':return 'Blackout'
    if style=='Melodico':return ('Giro singolo','Rimbalzo')[phrase%2]
    if style=='Ritmico':return ('Due cassoni','Tre coppie','Taglio laterale','Alternanza')[phrase%4]
    if style=='Dinamico':return ('Cascata larga','Parete di luce','Apertura larga','Due cassoni','Tre coppie','Taglio laterale')[phrase%6]
    if style=='Speculare':return 'Specchio'
    if style=='Minimal':return 'Respiro'
    return {'Drop':('Parete di luce','Due cassoni','Tre coppie')[phrase%3],
            'Crescita':('Apertura larga','Tre coppie','Taglio laterale')[phrase%3],
            'Voce':('Due cassoni','Apertura larga','Ventaglio')[phrase%3],
            'Ritmo':('Due cassoni','Cascata larga','Tre coppie','Taglio laterale')[phrase%4],
            'Intenso':('Parete di luce','Due cassoni','Cascata larga')[phrase%3],
            'Calma':('Specchio','Coppie esterne')[phrase%2]}.get(section,'Due cassoni')

@dataclass(frozen=True)
class Cue:
    start: float
    duration: float
    section: str
    effect: str
    mask: int
    mobile: bool=False

class Score:
    def __init__(self,track_id,cues,duration,drops=()):
        self.track_id=track_id;self.cues=tuple(cues);self.times=tuple(c.start for c in cues);self.duration=duration;self.drops=tuple(drops)
        self.attack_times=tuple(c.start for c in cues if c.effect!='Rincorsa')
    def next_cue(self,t):
        i=bisect_right(self.times,t)
        return self.cues[i] if i<len(self.cues) else None
    def next_drop(self,t):
        i=bisect_right(self.drops,t)
        return self.drops[i] if i<len(self.drops) else None
    def cue_at(self,t):
        i=bisect_right(self.times,t)-1
        if i>=0 and t<self.cues[i].start+self.cues[i].duration:return self.cues[i]
        return None

def section_of(f,t):
    if f.quiet or f.energy<.035:return 'Silenzio'
    if 0<=t-f.last_drop<1.6:return 'Drop'
    if f.suspense or f.building:return 'Crescita'
    if f.vocal>.60:return 'Voce'
    if f.intensity>.75:return 'Intenso'
    if f.energy<.25:return 'Calma'
    return 'Ritmo'

USE_BEAT_GRID=True

def track_beats(bass,rms,hop):
    """Offline beat tracker (v3.7): locks a steady grid onto the kick drum.

    Returns (beat_times,covered) where covered are (start,end) spans in which the
    tempo was confident. Window of 8 s every 2 s: onset envelope -> autocorrelation
    (80-180 BPM) -> best phase -> beats snapped to the nearest real attack, and
    dropped wherever no attack supports them (silence / breaks).
    """
    bass=np.asarray(bass,dtype=float);rms=np.asarray(rms,dtype=float);n=len(bass)
    if n<round(6/hop) or not np.any(bass):return [],[]
    def norm(x):
        ref=float(np.quantile(x,.95));return x/ref if ref>1e-12 else x*0
    b=norm(bass);r=norm(rms);k3=max(1,round(.03/hop))
    def rise(x):
        sm=np.convolve(x,np.ones(3)/3,mode='same');d=np.zeros_like(sm);d[k3:]=sm[k3:]-sm[:-k3];return np.maximum(0,d)
    env=rise(b)+.5*rise(r)
    win=max(3,round(.4/hop));env=np.maximum(0,env-np.convolve(env,np.ones(win)/win,mode='same'))
    W=round(8/hop);H=round(2/hop);lo=round(.33/hop);hi=round(.86/hop);beats=[];covered=[]
    starts=list(range(0,max(1,n-W//2),H))
    for wi,w0 in enumerate(starts):
        seg=env[w0:w0+W]
        if len(seg)<round(4/hop):continue
        seg=seg-seg.mean()
        spec=np.fft.rfft(seg,2*len(seg));acf=np.fft.irfft(spec*np.conj(spec))[:len(seg)]
        if acf[0]<=1e-12:continue
        acf=acf/acf[0];top=min(hi,len(seg)//2-1)
        if top<=lo:continue
        score=np.array([acf[l]+(.5*acf[2*l] if 2*l<len(seg) else 0) for l in range(lo,top+1)])
        l0=lo+int(np.argmax(score))
        if acf[l0]<.20:continue
        # parabolic refinement of the lag
        if 0<l0<len(acf)-1:
            a,bb,c=acf[l0-1],acf[l0],acf[l0+1];den=a-2*bb+c
            L=l0+(.5*(a-c)/den if abs(den)>1e-12 else 0.)
        else:L=float(l0)
        phases=[]
        for ph in range(int(L)+1):
            idx=np.round(ph+np.arange(0,len(seg)/L)*L).astype(int);idx=idx[idx<len(seg)]
            phases.append(float(seg[idx].sum()) if len(idx) else -1e9)
        ph=int(np.argmax(phases))
        first=0. if wi==0 else 3.;last=W*hop if (wi==len(starts)-1 or w0+W>=n) else 5.
        ref=float(np.quantile(env[w0:w0+W],.90))
        span=[]
        t=ph
        while t<len(seg):
            sec=t*hop
            if first<=sec<last:
                c=w0+int(round(t));lo_i=max(0,c-round(.04/hop));hi_i=min(n,c+round(.04/hop)+1)
                if hi_i>lo_i:
                    j=lo_i+int(np.argmax(env[lo_i:hi_i]))
                    if env[j]>=.30*ref and ref>0:span.append(j*hop)
            t+=L
        if span:
            beats.extend(span);covered.append((w0*hop+first,w0*hop+last))
    beats=sorted(beats);clean=[]
    for t in beats:
        if not clean or t-clean[-1]>=.20:clean.append(t)
    return clean,covered

class _Snap:
    """Light per-step copy of the Frame fields compose_score reads."""
    __slots__=('bpm','quiet','energy','vocal','intensity','building','suspense','last_drop','last_accent','last_beat')
    def __init__(self,f):
        for k in self.__slots__:setattr(self,k,getattr(f,k,0))

def build_score(pcm,rate,track_id,params,style='Automatico',pulse=.18,overrides=None,cancel=None):
    """Analyze actual PCM, use event timestamps rather than fabricated beat grid."""
    a=Analyzer(rate);step=max(1,round(rate*.010));beats=[];accents=[];drop_events=[];bass=[];rms=[]
    beat=-1e9;voice=-1e9;last_drop=-1e9;snaps=[]
    for i in range(0,len(pcm),step):
        if cancel and i%(step*100)==0 and cancel():raise ValueError("Analisi annullata: sessione cambiata")
        t=i/rate;f=a.process(pcm[i:i+step],t,params)
        bass.append(float(np.linalg.norm(a.prev[a.slices[0]])));rms.append(f.rms);snaps.append(_Snap(f))
        new_beat=f.last_beat>beat;new_voice=f.last_accent>voice
        beat=f.last_beat;voice=f.last_accent
        if f.last_drop>last_drop:
            last_drop=f.last_drop
            if not f.quiet and f.energy>=.035:drop_events.append((t,f,True))
        if not f.quiet and f.energy>=.035:
            if new_beat:beats.append((t,f,True))
            elif new_voice:accents.append((t,f,False))
    # Offline confirmation uses sustained bass return, not just the transient
    # that the live detector happened to mark. It can also discover a return
    # missed by the causal detector, but only on a measured beat/onset.
    drops=offline_drops(beats,drop_events,bass,rms,step/rate)
    if USE_BEAT_GRID:
        grid,covered=track_beats(bass,rms,step/rate)
        if len(grid)>=8:
            near=sum(any(abs(g-e[0])<=.07 for e in beats) for g in grid)
            if near>=.25*len(grid):
                hop=step/rate;merged=[]
                for g in grid:
                    f=snaps[min(len(snaps)-1,round(g/hop))]
                    if not f.quiet and f.energy>=.035:merged.append((g,f,True))
                # Where the tracker was not confident keep the plain detections.
                merged+=[e for e in beats if not any(a-.05<=e[0]<=b+.05 for a,b in covered)]
                beats=sorted(merged,key=lambda e:e[0])
    # The 32 ms analysis window detects an attack ~22 ms after it happened.
    # Offline we know the future, so move every event back onto the real onset.
    L=ONSET_LATENCY
    beats=[(max(0.,t-L),f,b) for t,f,b in beats];accents=[(max(0.,t-L),f,b) for t,f,b in accents]
    drops=[(max(0.,t-L),f,b) for t,f,b in drops]
    return compose_score(track_id,len(pcm)/rate,beats,accents,drops,style,pulse,overrides)


def offline_drops(beats,live_drops,bass,rms,hop):
    """Detect sustained bass entrances using evidence on both sides of an onset.

    This is a conservative structural heuristic, not a genre classifier.
    Isolated kicks, steady bass, and the first attack of a silent intro are
    not sufficient. A prior active phrase and a sustained return are required.
    """
    bass=np.asarray(bass,dtype=float);rms=np.asarray(rms,dtype=float)
    if len(bass)<round(4/hop) or not np.any(bass):return []
    ref=float(np.quantile(bass,.80));level=float(np.quantile(rms,.75))
    candidates={e[0]:e for e in beats};candidates.update({e[0]:e for e in live_drops})
    found=[]
    for t,event in sorted(candidates.items()):
        if t<2.0 or (found and t-found[-1][0]<3.0):continue
        k=round(t/hop);n=round(1.6/hop);h=max(1,round(.8/hop));head=max(1,round(.18/hop))
        if k+n>len(bass):continue
        pre=bass[max(0,k-round(1.8/hop)):max(0,k-round(.10/hop))]
        if len(pre)<h:continue
        earlier=rms[max(0,k-round(8/hop)):max(0,k-round(.18/hop))]
        if not len(earlier) or np.quantile(earlier,.65)<max(.0003,level*.12):continue
        before=float(np.mean(pre));first=float(np.mean(bass[k:k+h]));second=float(np.mean(bass[k+h:k+n]));after=min(first,second)
        floor=max(.0006,ref*.27,before*1.85)
        if after<floor or float(np.mean(bass[k:k+head]))<max(floor*.55,after*.40):continue
        # Require a meaningful share of the new section to contain bass.
        if float(np.mean(bass[k:k+n]>max(.0003,before*1.3,after*.35)))<.24:continue
        found.append(event)
    return found


def compose_score(track_id,duration,beats,accents,drop_events,style='Automatico',pulse=.18,overrides=None):
    """Build a musical score from observed attacks and stable measured beat pairs.

    Confirmed drops anchor the score. Up to eight seconds of preceding rhythm
    form a chase between banks; the drop itself is a full-stage accent. The
    ensuing phrase combines full looks and spatial patterns. Fog remains a
    separate event consumed by the hardware controller, never a mask bit.
    """
    overrides=overrides or {}
    selected=[]
    for event in sorted(drop_events,key=lambda e:e[0]):
        if not selected or event[0]-selected[-1][0]>=.28:selected.append(event)
    drop_times=[e[0] for e in selected];accepted_beats=[]
    for event in beats:
        t=event[0];j=bisect_left(drop_times,t)
        if (j and t-drop_times[j-1]<.21) or (j<len(drop_times) and drop_times[j]-t<.21):continue
        if not accepted_beats or t-accepted_beats[-1][0]>=.21:accepted_beats.append(event)
    # Optional off-beat responses ONLY between actual neighbouring beats when
    # their tempo is stable. They are never extrapolated into silence or across
    # a structural drop. Each response alternates the fixture look, not CH7/8.
    subdivisions=[]
    for i in range(3,len(accepted_beats)):
        previous=accepted_beats[i-1];current=accepted_beats[i]
        window=[accepted_beats[j][0]-accepted_beats[j-1][0] for j in range(i-2,i+1)]
        period=sum(window)/len(window)
        halfway=(previous[0]+current[0])/2
        if (not .40<=period<=.92 or max(abs(v-period) for v in window)>period*.095
            or getattr(previous[1],'quiet',False) or getattr(current[1],'quiet',False)
            or min(previous[1].energy,current[1].energy)<.12
            or any(abs(halfway-t)<.40 or 0<t-halfway<5.5 for t in drop_times)):
            continue
        subdivisions.append((halfway,previous[1],False))
    selected=sorted(selected+accepted_beats,key=lambda e:e[0]);beat_times=[x[0] for x in selected];accepted_voice=[]
    for event in accents:
        t=event[0];j=bisect_left(beat_times,t)
        if j and t-beat_times[j-1]<.20:continue
        if j<len(beat_times) and beat_times[j]-t<.20:continue
        if accepted_voice and t-accepted_voice[-1][0]<.21:continue
        accepted_voice.append(event)
    subdivision_times={e[0] for e in subdivisions}
    events=[]
    for event in sorted(selected+accepted_voice+subdivisions,key=lambda x:x[0]):
        if events and event[0]-events[-1][0]<.185:
            # Prefer the actual musical onset to a derived off-beat.
            if event[0] in subdivision_times:continue
            if events[-1][0] in subdivision_times:events[-1]=event
            continue
        events.append(event)
    cues=[];steps={};last_full=-1e9
    for counter,(t,f,is_beat) in enumerate(events):
        j=bisect_right(drop_times,t);previous=drop_times[j-1] if j else -1e9
        next_drop=drop_times[j] if j<len(drop_times) else math.inf
        period=max(.30,min(1.2,60/(f.bpm or 110)))
        ahead=next_drop-t;after=t-previous
        # Only actual musical attacks are used for anticipation. Silence is
        # never filled with synthetic chase steps.
        if 0<=after<min(4.0,8*period):
            section='Drop'
            k=steps.get(('drop',previous),0);steps['drop',previous]=k+1
            # The first cue hits the entire stage; later hits alternate with
            # spatial looks, avoiding a sustained rapid full-field strobe.
            if k==0 or (is_beat and k%2==0 and t-last_full>=.50):
                effect='Accento totale';mask=63;mobile=True;last_full=t
            else:
                effect=overrides.get('Drop') or ('Due cassoni','Parete di luce','Cascata larga')[k%3]
                mask=motif(effect,k);mobile=is_beat or mask.bit_count()>=4
        elif 0<ahead<=min(6.0,8*period):
            section='Suspense';key=('build',next_drop);k=steps.get(key,0);steps[key]=k+1
            # Choreographic reveal: separate banks earlier in the phrase,
            # then an additive 1 -> 2 -> 3 cassoni before the actual drop.
            # Contacts already ON at the drop do not need to be re-energised.
            effect='Cassoni in sequenza'
            if ahead<=3.1*period:
                mask=63 if ahead<=1.1*period else 15 if ahead<=2.1*period else 3
            else:
                mask=motif(effect,k)
            mobile=False
        else:
            section=section_of(f,t)
            if section=='Drop':section='Intenso'
            effect=overrides.get(section) or choose(style,section,counter//8)
            mask=motif(effect,steps.get(effect,0));steps[effect]=steps.get(effect,0)+1
            mobile=is_beat
        # A dense performance needs more than tiny flashes separated by long
        # blank gaps. The ESP's 100 ms contact protection remains unchanged.
        # v3.4: short punchy holds that always leave a visible OFF gap, so each
        # beat is a distinct flash instead of a merged, laggy block of light.
        hold=min(.24,max(.09,pulse*.80),.46*period)
        if section=='Suspense':hold=min(.30,max(.12,period*.45))
        if next_drop<math.inf:hold=min(hold,max(.03,next_drop-t-.10))
        if mask==63 and t-last_full<.48 and section!='Suspense' and effect!='Accento totale':mask=51
        if mask==63:last_full=t
        if t<duration:cues.append(Cue(t,min(hold,duration-t),section,effect,mask,mobile))
    # v3.5 fast chase: between two real beats, fill the gap with quick single-
    # lamp ticks on lamps NOT used by the neighbouring cues. Perceived tempo
    # doubles/triples while every individual relay still cycles >= 0.26 s.
    filled=[];last_on=[-1e9]*6
    for i,c in enumerate(cues):
        filled.append(c)
        for b in range(6):
            if c.mask>>b&1:last_on[b]=c.start
        if i+1>=len(cues):continue
        n=cues[i+1];d=n.start-c.start
        if (c.section not in ('Ritmo','Intenso','Drop') or n.section in ('Suspense','Calma','Silenzio')
                or not .22<=d<=1.25):continue
        slots=min(4,int(d/.115))
        if slots<2:continue
        # Only on a measured, stable tempo (same rule as the half-beat
        # subdivisions): never invent motion on irregular music or silence.
        around=[cues[k+1].start-cues[k].start for k in (i-1,i,i+1) if 0<=k<len(cues)-1]
        if i<1 or len(around)<3 or max(abs(v-d) for v in around)>d*.095 or any(x.effect=='Rincorsa' for x in (c,n)):continue
        new=[]
        for j in range(1,slots):
            t=c.start+d*j/slots
            # A lamp may tick if it flashed >= 0.22 s ago and, when the next beat
            # also uses it, is back OFF >= 0.22 s before that beat (relay cycle).
            free=[b for b in range(6) if t-last_on[b]>=.22 and (not n.mask>>b&1 or n.start-t>=.22)]
            if not free:continue
            free.sort(key=lambda x:last_on[x]);pick=free[:2] if len(free)>=3 else free[:1]
            mask=0
            for b in pick:last_on[b]=t;mask|=1<<b
            new.append(Cue(t,.08,c.section,'Rincorsa',mask,False))
        if new:
            if c.duration>new[0].start-c.start:
                filled[-1]=Cue(c.start,max(.08,new[0].start-c.start),c.section,c.effect,c.mask,c.mobile)
            filled.extend(new)
    cues=filled
    # Guarantee an OFF gap before the next cue wherever two cues share lamps
    # (except the additive buildup, which is latched on purpose).
    gap=.10
    for i in range(len(cues)-1):
        c,n=cues[i],cues[i+1]
        if c.section in ('Suspense',) or n.section=='Suspense':continue
        if (c.mask&n.mask) or (c.mobile and n.mobile):
            limit=max(.05,n.start-c.start-gap)
            if c.duration>limit:cues[i]=Cue(c.start,limit,c.section,c.effect,c.mask,c.mobile)
    return Score(track_id,cues,duration,drop_times)

def analyze_track(client,params,style,pulse,overrides=None,track_id=None):
    s=client.clock
    if not s.track_id or not s.analysis:raise ValueError('Abilita analisi brani scaricati in Pulse Music')
    if (not track_id or track_id==s.track_id) and s.duration>1800:raise ValueError('Analisi limitata a brani di 30 minuti')
    epoch=client.epoch;track=track_id or s.track_id
    if track!=s.track_id and track not in {t.id for t in s.upcoming}:raise ValueError('Brano non presente nella coda')
    selector=base64.urlsafe_b64encode(track.encode()).decode().rstrip('=')
    args=(client.host,client.port,client._token) if isinstance(client,PulseClient) else None
    if args is None:_,headers,raw=client.request('/v1/analysis?id='+selector,128*1024*1024,30)
    else:_,headers,raw=client.request('/v1/analysis?id='+selector,128*1024*1024,30,credentials=args)
    if headers.get('x-pulse-track-id-b64')!=selector or not raw:raise ValueError('Brano cambiato o file non disponibile')
    if 'content-length' in headers and int(headers['content-length'])!=len(raw):raise ValueError('Trasferimento audio incompleto')
    ffmpeg=shutil.which('ffmpeg')
    if not ffmpeg:
        from pathlib import Path
        hint=Path(__file__).resolve().parents[1]/'ffmpeg_path.txt'
        if hint.is_file():
            candidate=hint.read_text(encoding='utf-8-sig').strip()
            if os.path.isfile(candidate):ffmpeg=candidate
    if not ffmpeg:raise ValueError('FFmpeg non trovato: esegui lo script di installazione')
    with tempfile.TemporaryDirectory(prefix='nexus-analysis-') as tmp:
        source=os.path.join(tmp,'track.bin');dest=os.path.join(tmp,'track.pcm')
        with open(source,'wb') as f:f.write(raw)
        subprocess.run([ffmpeg,'-nostdin','-v','error','-y','-i',source,'-t','1801','-ac','1','-ar','16000','-f','s16le',dest],check=True,timeout=120,stdout=subprocess.DEVNULL,stderr=subprocess.PIPE,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        pcm=np.fromfile(dest,dtype='<i2').astype(np.float32)/32768
        if not len(pcm):raise ValueError('File audio vuoto')
        if len(pcm)>1800*16000:raise ValueError('Analisi limitata a brani di 30 minuti')
        score=build_score(pcm,16000,track,params,style,pulse,overrides,cancel=lambda:epoch!=client.epoch)
    if epoch!=client.epoch:raise ValueError('Collegamento cambiato durante analisi')
    return score

class Director:
    def __init__(self,settings=None):
        self.style='Automatico';self.overrides={};self.pulse=.18;self.offset=0.;self.source='Live';self.score=None
        self.auto_queue=True;self.auto_download=True;self.relay_profile='Bilanciato';self.lead=0.;self.engine='—'
        self.timing='Digitale';self.auto_strobe=True;self.digital_hits=0;self.digital_offset=0.;self.digital_seen=-1e9
        self._accent_cue=-1e9;self._accent_count=0;self._pending_audio_drop=None
        self.blackout=False;self.section='In ascolto';self.effect='—';self.count=0;self.last_event=-1e9;self.until=0.;self.mask=0;self.mobile=False
        self.active=False;self.position=0.;self.last_identity=None;self.steps={};self.scores={};self.cache_key=None;self.queue_busy=False;self.queue_status={};self.queue_retry={};self.disk_checked=set()
        self.drop_event=None;self.fog_valid=False;self.fog_identity=None;self._drop_pos=None;self._drop_time=None;self._drop_key=None;self._fired=set();self._play_key=None;self._live_drop=-1e9
        self.configure(settings or {})
    def configure(self,settings):
        self.style=settings.get('style','Automatico');self.pulse=settings.get('pulse_ms',180)/1000
        self.offset=settings.get('offset_ms',0)/1000;self.overrides=dict(settings.get('overrides',{}))
        self.auto_queue=bool(settings.get('auto_queue',True))
        self.auto_download=bool(settings.get('auto_download',True))
        self.relay_profile=settings.get('relay_profile','Bilanciato')
        self.timing=settings.get('timing','Digitale') if settings.get('timing','Digitale') in ('Digitale','Pulse') else 'Digitale'
        self.auto_strobe=bool(settings.get('auto_strobe',True))
    def settings(self):
        return {'style':self.style,'pulse_ms':round(self.pulse*1000),'offset_ms':round(self.offset*1000),
                'overrides':dict(self.overrides),'auto_queue':self.auto_queue,'auto_download':self.auto_download,'relay_profile':self.relay_profile,
                'timing':self.timing,'auto_strobe':self.auto_strobe}
    def reset_cache(self,key):
        if key!=self.cache_key:
            self.cache_key=key;self.scores.clear();self.score=None;self.queue_status.clear();self.queue_retry.clear();self.disk_checked.clear();self._drop_pos=None
    def store_score(self,score):
        self.scores.pop(score.track_id,None);self.scores[score.track_id]=score
        while len(self.scores)>33:self.scores.pop(next(iter(self.scores)))
        if self.active and self.last_identity and self.last_identity[0]==score.track_id:
            # Seamless hybrid transition: do not inherit an unexpired live
            # flash or a stale beat cursor after the prepared score arrives.
            self.last_event=-1e9;self._accent_cue=-1e9
            self.digital_hits=0;self.digital_offset=0.;self.digital_seen=-1e9
            self.dark()
    def score_for(self,track_id):
        return self.scores.get(track_id) or (self.score if self.score and self.score.track_id==track_id else None)
    def dark(self):
        self.mask=0;self.mobile=False;self.until=0.
    def start(self,source):
        self.source=source;self.active=True;self.blackout=False;self.last_identity=None;self.clear();self._drop_pos=None;self._drop_time=None;self._drop_key=None;self._fired.clear();self._play_key=None;self._live_drop=-1e9
    def clear(self):
        self.dark();self.last_event=-1e9;self.count=0;self.steps.clear()
        self.digital_hits=0;self.digital_offset=0.;self.digital_seen=-1e9
        self._accent_cue=-1e9;self._accent_count=0;self._pending_audio_drop=None
    def stop(self):self.active=False;self.clear();self.drop_event=None;self.fog_valid=False;self._drop_pos=None
    def track_drop(self,score,position,now,clock):
        key=(clock.track_id,clock.instance,clock.seek)
        play_key=key[:2]
        if play_key!=self._play_key:self._fired.clear();self._play_key=play_key
        old=self._drop_pos;elapsed=now-self._drop_time if self._drop_time is not None else -1
        same=key==self._drop_key
        self._drop_pos=position;self._drop_time=now;self._drop_key=key
        if not same or old is None or not 0<=elapsed<=.35 or not 0<=position-old<=.40:return
        j=bisect_right(score.drops,old)
        if j<len(score.drops) and score.drops[j]<=position and position-score.drops[j]<=.18:
            drop=score.drops[j]
            if not any(abs(drop-previous)<.50 for previous in self._fired):self._fired.add(drop);self.drop_event=(key,drop)

    def digital_sync(self,score,now,frame,clock_position):
        """Use Windows' measured audio transients to phase-correct Pulse timecode.

        Only align to measured non-synthetic score attacks. A lone stray beat
        cannot snap a show, and a long gap decays the correction back to zero.
        This does NOT change drop detection or synthesize missing beats.
        """
        fresh=(0 <= now-frame.at < .22 and
               0 <= now-frame.last_beat < .22 and frame.last_beat > self.digital_seen)
        if fresh:
            self.digital_seen=frame.last_beat
            heard_position=clock_position+(frame.last_beat-now)
            times=score.attack_times
            if times:
                j=bisect_left(times,heard_position)
                matches=[times[i] for i in (j-1,j) if 0<=i<len(times)]
                if matches:
                    nearest=min(matches,key=lambda t:abs(t-heard_position))
                    error=nearest-heard_position
                    if abs(error)<=.12:
                        self.digital_hits=min(20,self.digital_hits+1)
                        self.digital_offset=max(-.09,min(.09,self.digital_offset*.70+error*.30))
        if self.digital_seen>0 and now-self.digital_seen>3.:
            self.digital_offset*=.94
        return max(0.,clock_position+(self.digital_offset if self.digital_hits>=2 else 0.))

    def _accent(self,mask,mobile,section,when,effect):
        """Extra full-stage musical accents, never an independent strobe clock.

        The relay guard and ESP firmware still control actual switching rates.
        No CH7 or CH8 bits can enter this path.
        """
        if self.auto_strobe and when > self._accent_cue and effect!='Rincorsa':
            self._accent_cue=when
            self._accent_count+=1
            if (section=='Drop' and self._accent_count%2==0 or
                section=='Intenso' and self._accent_count%4==0):
                return 63,True
        return mask&63,bool(mobile)

    def digital_score_look(self,now,frame,score):
        """Use *observed* WASAPI attacks as the beat clock for prepared looks.

        The score provides sections, suspense, drops and motifs; only real
        digital beats trigger light changes. No fabricated constant BPM grid,
        no catch-up flashes after glitches, and silence means output OFF.
        """
        if not (0 <= now-frame.at < .25) or frame.quiet or (frame.rms <= 0 and frame.energy <= 0):
            self.dark()
            self.section='Attesa battiti audio digitale'
            return 0,False
        # A timecode drop is an expectation, not proof of an audible impact.
        # For local digital capture, wait briefly for a REAL beat/onset before
        # forwarding the dedicated CH7 fog event. Skip if it never arrives.
        if self.drop_event is not None:
            self._pending_audio_drop=(self.drop_event,now+.30)
            self.drop_event=None
        if self._pending_audio_drop is not None:
            event,deadline=self._pending_audio_drop
            if now>deadline:
                self._pending_audio_drop=None
            elif (0<=now-frame.last_beat<.20 and
                  abs(self.position-event[1])<=.34):
                self.drop_event=event
                self._pending_audio_drop=None
        detected_beat=(frame.last_beat>self.last_event and
                       0 <= now-frame.last_beat <= .18)
        detected_voice=(frame.last_accent>self.last_event and
                        0 <= now-frame.last_accent <= .14)
        event=frame.last_beat if detected_beat else frame.last_accent if detected_voice else None
        if event is not None and event-self.last_event>=.18:
            self.last_event=event
            period=60/(frame.bpm or 110.)
            i=bisect_right(score.times,self.position)-1
            context=score.cues[i] if i>=0 else None
            if context is not None and self.position-context.start>max(.80,period*1.6):
                context=None
            section=context.section if context else section_of(frame,now)
            effect=context.effect if context else choose(self.style,section,self.count//8)
            future=score.next_drop(self.position)
            behind=bisect_right(score.drops,self.position)-1
            last_drop=score.drops[behind] if behind>=0 else -1e9
            if 0 <= self.position-last_drop < 3.0:
                section='Drop'
                # No immediate reopening of all contacts at every half beat:
                # full beats alternate with wide spatial looks.
                effect=('Accento totale' if self.count%2==0 else
                        self.overrides.get('Drop') or 'Due cassoni')
                mask=63 if effect=='Accento totale' else motif(effect,self.count)
                mobile=True
            elif future is not None and 0 < future-self.position <= max(2.6,4.0*period):
                section='Suspense';effect='Cassoni in sequenza'
                gap=future-self.position
                mask=63 if gap<=1.05*period else 15 if gap<=2.1*period else 3
                mobile=False
            else:
                if context and context.effect != 'Rincorsa':
                    # Respect the pre-arranged style, without copying its
                    # sometimes inaccurate beat timestamps into the output.
                    effect=context.effect
                if effect not in MOTIFS:
                    effect=choose(self.style,section,self.count//8)
                if context and abs(self.position-context.start)<=.13 and context.effect!='Rincorsa':
                    # At a true score onset keep the fully prepared look.
                    # Away from it, advance that look on the measured digital
                    # beat rather than inventing a timecode beat.
                    mask=context.mask;mobile=context.mobile
                else:
                    mask=motif(effect,self.count)
                    mobile=detected_beat and section not in ('Calma','Voce','Silenzio')
            self.section=section;self.effect=effect
            self.mask,self.mobile=self._accent(mask,mobile,section,event,effect)
            self.count+=1
            # End this pulse before the next observed beat. The physical
            # relay guard enforces actual switching constraints separately.
            self.until=event+min(.24,max(.10,self.pulse*.8),.46*period)
        return (self.mask,self.mobile) if now<self.until else (0,False)

    def render(self,now,f,clock=None,require_pulse=False,digital_input=None):
        use_digital=self.timing=='Digitale' and (require_pulse if digital_input is None else bool(digital_input))
        self.drop_event=None;self.fog_valid=False;self.fog_identity=None
        if not self.active or self.blackout:
            self._drop_pos=None;self.dark();return 0,False
        if require_pulse or self.source in ('Timecode','Ibrida'):
            if not clock or not clock.fresh(now) or not clock.playing or not clock.track_id or clock.remote or clock.crossfade:
                self._drop_pos=None;self.dark();self.section='Pausa / sorgente non disponibile';return 0,False
            ident=(clock.track_id,clock.instance,clock.seek)
            if ident!=self.last_identity:self.clear();self.last_identity=ident
        if self.source in ('Timecode','Ibrida'):
            base_position=max(0.,clock.at(now)+self.offset+self.lead)
            score=self.score_for(clock.track_id)
            if use_digital and score and clock.analysis:
                self.position=self.digital_sync(score,now,f,base_position)
            else:
                self.position=base_position
            if score and clock.duration>0 and abs(score.duration-clock.duration)>max(3.,clock.duration*.03):
                self._drop_pos=None;self.dark();self.section='Durata partitura diversa dal brano';return 0,False
            # Respect the permission granted in Pulse Music for prepared
            # analysis, including after a revocation mid-session.
            if clock.analysis and score:
                self.engine=('Partitura + battiti WASAPI' if use_digital
                             else 'Partitura (griglia battiti)')
                self.fog_valid=True;self.fog_identity=ident;self.track_drop(score,self.position,now,clock)
                if use_digital and 0<=now-f.at<.25:
                    return self.digital_score_look(now,f,score)
                if use_digital:
                    self.engine='Partitura Pulse (WASAPI non disponibile)'
                self.dark()
                c=score.cue_at(self.position)
                i=bisect_right(score.times,self.position)-1
                context=c or (score.cues[i] if i>=0 and self.position-score.cues[i].start<.9 else None)
                self.section=context.section if context else 'Intervallo';self.effect=context.effect if context else '—'
                return self._accent(c.mask,c.mobile,c.section,c.start,c.effect) if c else (0,False)
            if self.source=='Timecode':
                self._drop_pos=None;self.dark()
                self.section=('Brano non analizzato · abilita preparazione e download' if clock.analysis
                              else 'Abilita analisi brani scaricati in Pulse Music')
                return 0,False
            # Ibrida: fallback only on the already selected Pulse PCM source.
            if not require_pulse or not (clock.audio or use_digital):
                self._drop_pos=None;self.dark();self.section=('Abilita condivisione PCM in Pulse Music' if not clock.audio
                                                             else 'Attesa audio PCM / partitura');return 0,False
        self._drop_pos=None
        self.engine=('Live uscita digitale Windows (partitura in attesa)' if use_digital
                     else 'Live PCM (nessuna partitura: meno preciso)' if self.source in ('Timecode','Ibrida') else 'Live')
        if not 0<=now-f.at<.28 or f.quiet:
            self.dark();self.section='Silenzio / audio assente';return 0,False
        self.fog_valid=True;self.fog_identity=self.last_identity if require_pulse else ('live',)
        if 0<=now-f.last_drop<.18 and f.last_drop>self._live_drop:
            self._live_drop=f.last_drop;self.drop_event=(self.fog_identity,f.last_drop)
        beat_fresh=self.last_event<f.last_beat<=now+.02 and f.last_beat>=now-.20
        event=f.last_beat if beat_fresh else f.last_accent
        if not beat_fresh and f.bpm:
            period=60/f.bpm;phase=event-f.last_beat
            if 0<=phase<=period and (phase<.26 or period-phase<.23):event=-1e9
        if self.drop_event and f.last_drop-self.last_event>=.34:
            event=f.last_drop;beat_fresh=True
        if self.last_event<event<=now+.02 and event>=now-.20 and event-self.last_event>=.19:
            self.last_event=event;self.section=section_of(f,now);self.effect=self.overrides.get(self.section) or choose(self.style,self.section,self.count//8)
            if self.drop_event:
                self.effect='Accento totale';self.mask=63;self.mobile=True
            elif self.section=='Crescita':
                self.effect='Cassoni in sequenza';self.mask=motif(self.effect,self.steps.get(self.effect,0));self.mobile=False
            else:
                self.mask=motif(self.effect,self.steps.get(self.effect,0))
                self.mobile=beat_fresh
            self.mask,self.mobile=self._accent(self.mask,self.mobile,self.section,event,self.effect)
            self.steps[self.effect]=self.steps.get(self.effect,0)+1;self.count+=1
            self.until=event+min(.24,max(.09,self.pulse*.80),.46*(60/(f.bpm or 110)))
        return (self.mask,self.mobile) if now<self.until else (0,False)
