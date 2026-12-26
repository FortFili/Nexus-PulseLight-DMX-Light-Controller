"""Independent checks of the denser professional relay score and Pulse queue."""
import copy
import json
import tempfile
import unittest
import io
import wave
import shutil
import threading
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
from nexus.audio import Frame
from nexus.config import DEFAULT,validate
from nexus.director import compose_score,Director,Cue,Score,MOTIFS,motif
from nexus.director_cache import load_score,save_score
from nexus.director_queue import prepare_one
from nexus.pulse_client import Clock
from nexus.pulse_client import PulseClient


def music(t,energy=.7):
    return Frame(at=t,energy=energy,rms=.1,bpm=120,intensity=.72,quiet=False)


class RelayChoreographyR32(unittest.TestCase):
    def test_wide_looks_and_half_beats_when_measured_stable(self):
        beats=[(i*.5,music(i*.5),True) for i in range(18)]
        score=compose_score('music',9.,beats,[],[])
        self.assertGreater(len(score.cues),len(beats))
        self.assertTrue(any(abs((c.start/.5)%1-.5)<.001 for c in score.cues))
        main=[c for c in score.cues if c.effect!='Rincorsa']  # v3.5 chase ticks are intentionally small
        self.assertGreater(sum(c.mask.bit_count()>=4 for c in main),len(main)//2)
        self.assertTrue(all(c.mask & ~63 == 0 for c in score.cues))
        self.assertTrue(all(b.start-a.start>=.11-1e-8 for a,b in zip(score.cues,score.cues[1:])))
        self.assertTrue(any(c.mobile for c in score.cues))
    def test_no_invented_half_beats_on_unstable_music_or_silence(self):
        beats=[(t,music(t),True) for t in (0.,.50,1.31,1.60,2.44,2.8,3.54)]
        score=compose_score('unstable',5.,beats,[],[])
        self.assertEqual(len(score.cues),len(beats))
        silent=[(i*.5,music(i*.5,0),True) for i in range(9)]
        s=compose_score('quiet',5.,silent,[],[])
        self.assertFalse(any(c.start%0.5 for c in s.cues))
    def test_drop_anchors_and_fog_channel_separation(self):
        beats=[(i*.5,music(i*.5),True) for i in range(22)]
        score=compose_score('concert',12.,beats,[],[(8.,music(8.),True)])
        self.assertEqual(score.cue_at(8.).mask,63)
        self.assertTrue(score.cue_at(8.).mobile)
        before=[c for c in score.cues if 3<=c.start<8 and c.section=='Suspense']
        self.assertGreaterEqual(len(before),8)
        self.assertTrue(all(c.mask in (3,12,48,15,63) and not c.mobile for c in before))
        self.assertEqual([c.mask for c in before[-3:]],[3,15,63])
        self.assertTrue(all(c.mask<64 for c in score.cues))
        self.assertEqual(score.drops,(8.,))
    def test_all_new_motifs_are_binary_and_use_several_channels(self):
        for name in MOTIFS:
            self.assertTrue(all(0<=motif(name,i)<=63 for i in range(30)))
        for name in ('Due cassoni','Tre coppie','Parete di luce','Apertura larga',
                     'Taglio laterale','Cascata larga','Risposta mobile'):
            self.assertGreaterEqual(max(motif(name,i).bit_count() for i in range(18)),4)
    def test_live_director_uses_wide_banks_and_stops_on_pause(self):
        d=Director();d.start('Ibrida')
        c=Clock(track_id='t',instance=1,playing=True,received=100,analysis=True,audio=True,duration=15)
        m,mobile=d.render(100.,Frame(at=100.,last_beat=100.,energy=.6,rms=.1,bpm=120,intensity=.7),c,True)
        self.assertGreaterEqual(m.bit_count(),4)
        self.assertTrue(mobile)
        self.assertEqual(d.render(100.1,Frame(),Clock(**{**c.__dict__,'playing':False}),True),(0,False))
    def test_settings_validate_and_remember_download_opt_in(self):
        p=copy.deepcopy(DEFAULT)
        p['director']={'style':'Dinamico','auto_queue':True,'auto_download':False,'pulse_ms':180}
        parsed=validate(p)['director']
        self.assertTrue(parsed['auto_queue']);self.assertFalse(parsed['auto_download'])
        d=Director(parsed)
        self.assertFalse(d.settings()['auto_download']);self.assertEqual(d.style,'Dinamico')


class PulsePreloadR32(unittest.TestCase):
    def test_real_http_preparation_download_analysis_and_timecode(self):
        if not shutil.which('ffmpeg'):self.skipTest('FFmpeg non disponibile')
        import numpy as np
        from nexus.audio import demo_block
        with io.BytesIO() as sound:
            with wave.open(sound,'wb') as wav:
                wav.setnchannels(1);wav.setsampwidth(2);wav.setframerate(16000)
                wav.writeframes((demo_block(0,16000*6)*25000).astype('<i2').tobytes())
            music_bytes=sound.getvalue()
        downloaded=[False];urls=[]
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def respond(self,raw,code=200,extra=None):
                self.send_response(code)
                self.send_header('Content-Length',str(len(raw)))
                for k,v in (extra or {}).items():self.send_header(k,v)
                self.end_headers();self.wfile.write(raw)
            def do_GET(self):
                urls.append(self.path)
                if self.headers.get('Authorization')!='Bearer test':self.send_error(401);return
                if self.path=='/v1/preparation':
                    status='DOWNLOADED' if downloaded[0] else 'NOT_DOWNLOADED'
                    self.respond(json.dumps({'tracks':[{'id':'song','download':status}]}).encode())
                elif self.path=='/v1/analysis?id=c29uZw' and downloaded[0]:
                    self.respond(music_bytes,extra={'X-Pulse-Track-Id-B64':'c29uZw'})
                else:self.send_error(404)
            def do_POST(self):
                urls.append(self.path)
                if self.headers.get('Authorization')!='Bearer test':self.send_error(401);return
                if self.path!='/v1/prepare?id=c29uZw':self.send_error(404);return
                downloaded[0]=True;self.respond(b'',202)
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler)
        threading.Thread(target=server.serve_forever,daemon=True).start()
        client=PulseClient();client.host='127.0.0.1';client.port=server.server_port;client._token='test'
        client.clock=Clock(track_id='song',analysis=True,duration=6.)
        try:
            self.assertEqual(prepare_one(client,'song',DEFAULT['audio'],'Automatico',.18,{},True),('Download in coda',None))
            state,score=prepare_one(client,'song',DEFAULT['audio'],'Automatico',.18,{},True)
            self.assertEqual(state,'Pronto');self.assertGreater(len(score.cues),5)
            self.assertEqual(score.track_id,'song');self.assertTrue(all(c.mask<=63 for c in score.cues))
            self.assertEqual(urls.count('/v1/prepare?id=c29uZw'),1)
            d=Director();d.store_score(score);d.start('Timecode')
            chosen=next(c for c in score.cues if c.mask)
            clock=Clock(track_id='song',playing=True,position=chosen.start,received=100,analysis=True,duration=score.duration)
            self.assertEqual(d.render(100.,Frame(),clock)[0],chosen.mask)
        finally:
            client.close();server.shutdown();server.server_close()
    def test_requests_missing_download_then_analyzes_when_ready(self):
        calls=[];status=['NOT_DOWNLOADED']
        class Fake:
            epoch=1;host='127.0.0.1';port=18765;_token='test'
            capabilities={'downloadRequests':True}
            clock=Clock(track_id='id',analysis=True)
            def request(self,path,**options):
                calls.append((path,options.get('method','GET')))
                if path=='/v1/preparation':return 200,{},json.dumps({'tracks':[{'id':'id','download':status[0]}]}).encode()
                if path.startswith('/v1/prepare?id='):return 202,{},b''
                raise AssertionError(path)
        f=Fake()
        first=prepare_one(f,'id',DEFAULT['audio'],'Automatico',.2,{},True)
        self.assertEqual(first,('Download in coda',None))
        self.assertEqual(calls[-1],('/v1/prepare?id=aWQ','POST'))
        status[0]='DOWNLOADED'
        expected=Score('id',[Cue(.2,.2,'Ritmo','Due cassoni',15)],3.)
        with patch('nexus.director_queue.analyze_track',return_value=expected) as analyze:
            ready=prepare_one(f,'id',DEFAULT['audio'],'Automatico',.2,{},True)
        self.assertEqual(ready,('Pronto',expected));self.assertEqual(analyze.call_count,1)
    def test_cannot_autodownload_without_pulse_permission(self):
        class Fake:
            epoch=1;host='127.0.0.1';port=18765;_token='test'
            capabilities={'downloadRequests':False}
            clock=Clock(track_id='id',analysis=True)
            def request(self,path,**options):
                self.assert_path=path
                if path=='/v1/preparation':return 200,{},b'{"tracks":[{"id":"id","download":"NOT_DOWNLOADED"}]}'
                raise AssertionError('No unapproved download request should be sent')
        msg,result=prepare_one(Fake(),'id',DEFAULT['audio'],'Automatico',.18,{},True)
        self.assertIsNone(result);self.assertIn('Abilita',msg)
    def test_cache_roundtrip_and_reject_tampering(self):
        score=Score('a', [Cue(0.,.22,'Ritmo','Due cassoni',15,True),Cue(.5,.2,'Ritmo','Onda',60)],1.,(.5,))
        with tempfile.TemporaryDirectory() as tmp, patch('nexus.director_cache.DIR',Path(tmp)):
            self.assertTrue(save_score(score,'musica-default'))
            cached=load_score('a','musica-default')
            self.assertEqual(cached.cues,score.cues)
            self.assertIsNone(load_score('a','another-version'))
            f=next(Path(tmp).glob('*.json'))
            self.assertEqual(len(f.stem),64);self.assertNotEqual(f.stem,'a')
            data=json.loads(f.read_text());data['cues'][0][4]=128;f.write_text(json.dumps(data))
            self.assertIsNone(load_score('a','musica-default'))
    def test_cache_never_contains_access_tokens(self):
        score=Score('track', [Cue(0,.3,'Ritmo','Due cassoni',15)],1.)
        with tempfile.TemporaryDirectory() as tmp,patch('nexus.director_cache.DIR',Path(tmp)):
            self.assertTrue(save_score(score,'settings'))
            self.assertNotIn('Bearer',next(Path(tmp).glob('*.json')).read_text())
    def test_no_download_without_opt_in(self):
        calls=[]
        class Fake:
            epoch=1;host='127.0.0.1';port=18765;_token='test';capabilities={'downloadRequests':True}
            clock=Clock(track_id='id',analysis=True)
            def request(self,path,**options):
                calls.append(path)
                return 200,{},b'{"tracks":[{"id":"id","download":"NOT_DOWNLOADED"}]}'
        self.assertEqual(prepare_one(Fake(),'id',DEFAULT['audio'],'Automatico',.18,{},False),('Da scaricare',None))
        self.assertEqual(calls,['/v1/preparation'])

if __name__=='__main__':unittest.main()
