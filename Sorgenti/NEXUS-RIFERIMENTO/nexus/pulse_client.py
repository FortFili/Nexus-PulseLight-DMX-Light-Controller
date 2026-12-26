"""Pulse Music R22 API v1. Separate state and PCM workers; no token on disk or redirects."""
from dataclasses import dataclass,replace
import http.client
import ipaddress
import json
import math
import struct
import threading
import time
from collections import deque

MAX_PCM = 2*1024*1024

@dataclass(frozen=True)
class Track:
    id: str
    title: str = ''
    artist: str = ''

def queue_tracks(obj, current):
    result=[];seen={current}
    raw=obj.get('upcoming') or []
    if not isinstance(raw,list):raw=[]
    for item in [obj.get('nextTrack')]+raw[:32]:
        if not isinstance(item,dict):continue
        key=item.get('id')
        if not isinstance(key,str) or not key or len(key.encode('utf-8'))>512 or key in seen:continue
        seen.add(key);result.append(Track(key,str(item.get('title') or '')[:250],str(item.get('artist') or '')[:250]))
    return tuple(result[:32])

@dataclass(frozen=True)
class Clock:
    track_id: str = ''
    title: str = ''
    artist: str = ''
    instance: int = 0
    seek: int = 0
    position: float = 0.
    duration: float = 0.
    speed: float = 1.
    playing: bool = False
    received: float = 0.
    sampled_ns: int = 0
    stream: str = ''
    remote: bool = False
    crossfade: bool = False
    analysis: bool = False
    audio: bool = False
    sampled_local: float = 0.
    upcoming: tuple = ()
    def fresh(self, now):
        return 0 <= now-self.received < .6
    def at(self, now):
        p=self.position+(max(0.,now-self.received)*self.speed if self.playing else 0.)
        return min(self.duration,p) if self.duration>0 else p

def decode_state(obj, received, rtt=0.):
    if obj.get('protocol')!=1: raise ValueError('Versione API non supportata')
    track=obj.get('track') or {}
    speed=float(obj['speed']); age=float(obj.get('sampleAgeMs',0))/1000
    pos=float(obj['positionMs'])/1000; duration=float(obj['durationMs'])/1000
    if not all(map(math.isfinite,(speed,age,pos,duration))) or not 0<=speed<=4 or not 0<=age<1:
        raise ValueError('Clock Pulse non valido o scaduto')
    playing=obj.get('status')=='playing'
    pos=max(0.,pos)+(age+rtt/2)*speed if playing else max(0.,pos)
    return Clock(str(track.get('id') or ''),str(track.get('title') or ''),str(track.get('artist') or ''),
                 int(obj['instance']),int(obj['seekRevision']),pos,max(0.,duration),speed,playing,received,
                 int(obj['sampledMonotonicNs']),str(obj.get('audioStreamId') or ''),bool(obj.get('remote')),
                 bool(obj.get('crossfade')),bool(obj.get('analysisEnabled')),bool(obj.get('audioStreamId')),received-age-rtt/2,queue_tracks(obj,str(track.get('id') or '')))

class ClockSmoother:
    """NTP-style clock filter (v3.6).

    Each /v1/state sample carries HTTP jitter (+-10..30 ms) that used to make
    every cue fire early/late by a random amount. The position-vs-local-time
    offset is now the median of the lowest-RTT samples of the last ~1 s, so the
    timecode runs smoothly. A real jump (>150 ms) or a new track/seek resets it.
    """
    def __init__(self,size=24):
        self.samples=deque(maxlen=size);self.key=None
    def _estimate(self):
        best=sorted(self.samples)[:max(3,len(self.samples)*2//5)]
        offsets=sorted(o for _,o in best)
        return offsets[len(offsets)//2]
    def update(self,clock,rtt,end):
        key=(clock.track_id,clock.instance,clock.seek,clock.playing,clock.speed)
        if key!=self.key or not clock.playing:
            self.key=key;self.samples.clear()
        if not clock.playing:return clock
        offset=clock.position-end*clock.speed
        if self.samples and abs(offset-self._estimate())>.15:self.samples.clear()
        self.samples.append((max(0.,rtt),offset))
        return replace(clock,position=self._estimate()+end*clock.speed)

def decode_pcm(data):
    """Kotlin DataOutputStream uses big-endian length prefixes; samples are LE."""
    if len(data)>MAX_PCM: raise ValueError('PCM troppo grande')
    offset=0
    while offset<len(data):
        if len(data)-offset<8: raise ValueError('Header PCM incompleto')
        h,n=struct.unpack_from('>II',data,offset); offset+=8
        if not 1<=h<=8192 or not 0<n<=65536 or offset+h+n>len(data): raise ValueError('Frame PCM non valido')
        meta=json.loads(data[offset:offset+h]); offset+=h
        rate=int(meta['sampleRate']); channels=int(meta['channels'])
        if meta['format']!='s16le' or not 8000<=rate<=192000 or not 1<=channels<=8 or n%(channels*2):
            raise ValueError('Formato PCM non supportato')
        yield meta,data[offset:offset+n]
        offset+=n

class PulseHTTPError(ValueError):
    def __init__(self,status):
        self.status=status;super().__init__(f'Pulse Music HTTP {status}')

class PulseClient:
    def __init__(self):
        self.clock=Clock(); self.status='Non collegato';self.want_pcm=False
        self.capabilities={}
        self._stop=threading.Event();self._thread=None;self._audio_thread=None;self.pcm_status='PCM non richiesto';self._lock=threading.Lock();self._pcm=deque(maxlen=256)
        self.host='127.0.0.1';self.port=18765;self._token='';self.epoch=0
    def connect(self,host,port,token):
        address=ipaddress.IPv4Address(host.strip())
        if not (address.is_loopback or any(address in ipaddress.IPv4Network(n) for n in ('10.0.0.0/8','172.16.0.0/12','192.168.0.0/16'))):
            raise ValueError('Usa 127.0.0.1 oppure un IPv4 privato LAN')
        if not 1<=int(port)<=65535 or not token.strip() or any(c in token for c in '\r\n'):
            raise ValueError('Porta o token non validi')
        self.close();self.host=str(address);self.port=int(port);self._token=token.strip();self.status='Collegamento…'
        self._stop=threading.Event();stop=self._stop;self.epoch+=1
        creds=(self.host,self.port,self._token)
        self._thread=threading.Thread(target=self._run,args=(stop,creds),daemon=True,name='Pulse clock');self._thread.start()
        self._audio_thread=threading.Thread(target=self._audio_loop,args=(stop,creds),daemon=True,name='Pulse PCM');self._audio_thread.start()
    def close(self):
        self._stop.set();self.epoch+=1
        for thread in (self._thread,self._audio_thread):
            if thread and thread.is_alive() and thread is not threading.current_thread():thread.join(.6)
        with self._lock:self._pcm.clear()
        self.clock=Clock();self.status='Non collegato';self.pcm_status='PCM non richiesto';self._token='';self.capabilities={}
    def request(self,path,limit=MAX_PCM,timeout=.45,credentials=None,method="GET",accepted=(200,204)):
        host,port,token=credentials or (self.host,self.port,self._token)
        if not token: raise ValueError('Collega Pulse Music')
        conn=http.client.HTTPConnection(host,port,timeout=timeout)
        try:
            conn.request(method,path,headers={'Authorization':'Bearer '+token,'Accept-Encoding':'identity'})
            response=conn.getresponse();code=response.status;headers=dict((k.lower(),v) for k,v in response.getheaders())
            if code not in accepted:raise PulseHTTPError(code)
            data=response.read(limit+1)
            if len(data)>limit:raise ValueError('Risposta troppo grande')
            return code,headers,data
        finally:conn.close()
    def pull(self,now):
        s=self.clock
        if not s.fresh(now) or not s.playing or s.remote or s.crossfade or not s.stream:return None
        with self._lock:
            while self._pcm and now-self._pcm[0][0]>.12:self._pcm.popleft()
            if self._pcm and self._pcm[0][0]<=now+.005:return self._pcm.popleft()
        return None
    def _run(self,stop,creds):
        while not stop.is_set():
            try:
                self._session(stop,creds)
                return
            except Exception as exc:
                if stop.is_set():return
                self.clock=Clock()
                with self._lock:self._pcm.clear()
                if isinstance(exc,PulseHTTPError) and exc.status in (401,403):
                    self.status='Token non autorizzato: ricollega Pulse Music';return
                self.status='Riconnessione · '+str(exc)
                if stop.wait(.35):return
    @staticmethod
    def _identity(s):
        return (s.track_id,s.instance,s.seek,s.stream,s.playing,s.remote,s.crossfade)
    def _session(self,stop,creds):
        identity=None;smoother=ClockSmoother()
        _,_,raw=self.request('/v1/info',credentials=creds)
        info=json.loads(raw)
        if info.get('protocol')!=1:raise ValueError('API diversa da v1')
        self.capabilities={k:bool(info.get(k)) for k in ('fullTrackAnalysis','queueAnalysis','downloadRequests','audioEnabled')}
        while not stop.is_set():
            now=time.monotonic()
            _,_,raw=self.request('/v1/state',credentials=creds);end=time.monotonic()
            s=smoother.update(decode_state(json.loads(raw),end,end-now),end-now,end)
            if stop.is_set():return
            key=self._identity(s)
            with self._lock:
                if key!=identity:self._pcm.clear();identity=key
                self.clock=s
            self.status='Collegato · '+('Riproduzione' if s.playing else 'Pausa / buffering')
            # Timecode must continue following the player when PCM is disabled,
            # temporarily unavailable, or delayed by a network request.
            stop.wait(.035)
    def _audio_loop(self,stop,creds):
        after=0;identity=None;generation=None;last_capture=None
        while not stop.is_set():
            now=time.monotonic();s=self.clock;key=self._identity(s)
            if key!=identity:
                after=0;generation=None;last_capture=None;identity=key
            if not (self.want_pcm and s.fresh(now) and s.playing and s.stream and not s.remote and not s.crossfade):
                after=0;generation=None;last_capture=None
                with self._lock:
                    if stop.is_set():return
                    self._pcm.clear()
                self.pcm_status='PCM in attesa' if self.want_pcm else 'PCM non richiesto'
                stop.wait(.035);continue
            try:
                _,_,raw=self.request('/v1/audio?after='+str(after),credentials=creds,timeout=.35)
                now=time.monotonic()
                if stop.is_set():return
                if key!=self._identity(self.clock):continue
                self.pcm_status='PCM attivo' if raw else 'PCM in attesa'
                for m,pcm in decode_pcm(raw):
                    seq=int(m['sequence']);after=max(after,seq)
                    if m['streamId']!=s.stream or int(m['instance'])!=s.instance:continue
                    rate=int(m['sampleRate']);channels=int(m['channels']);gen=int(m['generation'])
                    cap=int(m['capturedMonotonicNs']); queued=max(0,min(2000,int(m['queuedMs'])))/1000
                    target=s.sampled_local+(cap-s.sampled_ns)/1e9+queued
                    if target<now-.12 or target>now+2:continue
                    gap=gen!=generation or (last_capture is not None and abs(cap-last_capture)>250_000_000)
                    generation=gen;last_capture=cap
                    size=max(1,round(rate*.010))*channels*2
                    with self._lock:
                        if stop.is_set():return
                        if key!=self._identity(self.clock):break
                        if gap:self._pcm.clear()
                        for i in range(0,len(pcm),size):
                            part=pcm[i:i+size];t=target+i/(rate*channels*2)
                            if t>=now-.12:self._pcm.append((t,part,channels,rate,gap and i==0))
            except Exception as exc:
                if stop.is_set():return
                self.pcm_status='PCM non disponibile · '+str(exc)
                with self._lock:self._pcm.clear()
                after=0;generation=None;last_capture=None
                stop.wait(.30);continue
            stop.wait(.025)
