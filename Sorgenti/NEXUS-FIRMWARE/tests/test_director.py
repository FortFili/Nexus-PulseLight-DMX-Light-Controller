import copy,json,struct,time,threading,unittest
from dataclasses import replace
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
import numpy as np
from nexus.config import DEFAULT
from nexus.audio import Frame,demo_block
from nexus.director import Director,Score,Cue,build_score,MOTIFS,motif
from nexus.pulse_client import PulseClient,decode_state,decode_pcm,Clock
from nexus.desk import Desk

def state(**updates):
    s=dict(protocol=1,track={'id':'id','title':'Demo','artist':'Test'},instance=1,seekRevision=0,positionMs=2000,durationMs=30000,speed=1.,status='playing',sampledMonotonicNs='1000000000',sampleAgeMs=20,audioStreamId='stream',analysisEnabled=True,remote=False,crossfade=False)
    s.update(updates);return s

def packet(meta,raw):
    h=json.dumps(meta).encode();return struct.pack('>II',len(h),len(raw))+h+raw

class Protocol(unittest.TestCase):
    def test_clock_age_and_seek(self):
        c=decode_state(state(),10,.04);self.assertAlmostEqual(c.at(10.2),2.24);self.assertAlmostEqual(c.sampled_local,9.96)
        paused=decode_state(state(status='paused',positionMs=9000,seekRevision=2),10)
        self.assertEqual(paused.at(10.3),9);self.assertEqual(paused.seek,2)
        self.assertFalse(c.fresh(11))
    def test_pcm_framing(self):
        m=dict(sampleRate=16000,channels=2,format='s16le',sequence=2);p=packet(m,b'\0'*8)
        self.assertEqual(list(decode_pcm(p+p)),[(m,b'\0'*8)]*2)
        for bad in (p[:-1],b'xx',packet({**m,'channels':0},b'\0'*8)):
            with self.assertRaises(ValueError):list(decode_pcm(bad))
    def test_authenticated_http_and_pause(self):
        received=[];playing=[True];serial=[0]
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def do_GET(self):
                received.append((self.path,self.headers.get('Authorization')))
                if self.headers.get('Authorization')!='Bearer test':self.send_error(401);return
                if self.path=='/v1/info':raw=b'{"protocol":1}'
                elif self.path=='/v1/state':raw=json.dumps(state(status='playing' if playing[0] else 'paused',sampledMonotonicNs=str(time.monotonic_ns()),sampleAgeMs=0)).encode()
                elif self.path.startswith('/v1/audio?after='):
                    serial[0]+=1
                    meta=dict(streamId='stream',instance=1,sequence=serial[0],generation=1,capturedMonotonicNs=str(time.monotonic_ns()),queuedMs=10,sampleRate=16000,channels=1,format='s16le')
                    raw=packet(meta,b'\0'*320)
                else:self.send_error(404);return
                self.send_response(200);self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler);threading.Thread(target=server.serve_forever,daemon=True).start()
        c=PulseClient();c.want_pcm=True
        try:
            c.connect('127.0.0.1',server.server_port,'test');deadline=time.monotonic()+2;item=None
            while time.monotonic()<deadline and item is None:
                item=c.pull(time.monotonic());time.sleep(.01)
            self.assertIsNotNone(item);self.assertTrue(c.clock.playing)
            playing[0]=False;deadline=time.monotonic()+2
            while c.clock.playing and time.monotonic()<deadline:time.sleep(.02)
            self.assertFalse(c.clock.playing);time.sleep(.05);self.assertIsNone(c.pull(time.monotonic()))
            self.assertTrue(all(auth=='Bearer test' for _,auth in received));self.assertTrue(any('/v1/audio?after=' in p for p,_ in received))
        finally:c.close();server.shutdown();server.server_close()
    def test_reject_public_host(self):
        with self.assertRaises(ValueError):PulseClient().connect('8.8.8.8',18765,'test')

class Regia(unittest.TestCase):
    def test_motifs_are_binary_and_no_fog(self):
        for name in MOTIFS:
            for k in range(24):self.assertTrue(0<=motif(name,k)<=63)
    def test_timecode_pause_seek_switch_and_stale(self):
        d=Director();d.score=Score('id',[Cue(2,.2,'Ritmo','Giro singolo',1,True),Cue(5,.2,'Drop','Accento',9)],10);d.start('Timecode')
        c=Clock(track_id='id',instance=1,position=2,playing=True,received=10,duration=10,analysis=True)
        self.assertEqual(d.render(10.05,Frame(),c),(1,True))
        self.assertEqual(d.render(10.3,Frame(),c),(0,False))
        self.assertEqual(d.render(10.05,Frame(),replace(c,playing=False)),(0,False))
        self.assertEqual(d.render(10.05,Frame(),replace(c,position=5,seek=1)),(9,False))
        self.assertEqual(d.render(10.05,Frame(),replace(c,track_id='different')),(0,False))
        self.assertEqual(d.render(11,Frame(),c),(0,False))
    def test_live_uses_accent_once_and_blackout(self):
        d=Director();d.start('Live');f=Frame(at=10,energy=.8,rms=.1,bpm=120,last_beat=10)
        self.assertNotEqual(d.render(10.01,f)[0],0);n=d.count;d.render(10.05,f);self.assertEqual(n,d.count)
        self.assertEqual(d.render(10.25,f),(0,False));d.blackout=True;self.assertEqual(d.render(10.1,f),(0,False))
    def test_actual_synthetic_audio_score(self):
        pcm=demo_block(0,16000*8);score=build_score(pcm,16000,'demo',DEFAULT['audio'])
        self.assertGreater(len(score.cues),5)
        self.assertTrue(all(c.duration>0 and 0<=c.mask<=63 for c in score.cues))
        self.assertTrue(all(b.start-a.start>=.11 for a,b in zip(score.cues,score.cues[1:])))
        silent=build_score(np.zeros(16000),16000,'silent',DEFAULT['audio']);self.assertEqual(len(silent.cues),0)
    def test_desk_arming_and_off(self):
        class Audio:
            frame=Frame()
            def select(self,*a):pass
            def close(self):pass
        d=Desk(copy.deepcopy(DEFAULT),{},Audio());d.arm();d.show.select('Regia',0);d.director.start('Live')
        now=time.monotonic();d.audio.frame=Frame(at=now,energy=.8,rms=.1,bpm=120,last_beat=now)
        d.tick();self.assertNotEqual(d.display_relay_mask&63,0);d.off();d.tick();self.assertEqual(d.display_relay_mask,0);self.assertFalse(d.director.active)

class OfflineExport(unittest.TestCase):
    def test_ffmpeg_downloaded_track_pipeline(self):
        import io,wave,shutil
        from nexus.director import analyze_track
        if not shutil.which('ffmpeg'):self.skipTest('FFmpeg non disponibile')
        buf=io.BytesIO()
        with wave.open(buf,'wb') as f:
            f.setnchannels(1);f.setsampwidth(2);f.setframerate(16000)
            f.writeframes((demo_block(0,16000*5)*30000).astype('<i2').tobytes())
        class Download:
            epoch=1
            clock=Clock(track_id='id',analysis=True,duration=5.)
            def request(self,path,*a):
                assert path=='/v1/analysis?id=aWQ'
                return 200,{'x-pulse-track-id-b64':'aWQ'},buf.getvalue()
        score=analyze_track(Download(),DEFAULT['audio'],'Automatico',.18)
        self.assertEqual(score.track_id,'id');self.assertAlmostEqual(score.duration,5.,places=2);self.assertGreater(len(score.cues),3)
    def test_saved_regia_profile(self):
        from nexus.config import validate
        p=copy.deepcopy(DEFAULT);p['director']={'style':'Dinamico','pulse_ms':185,'offset_ms':-40,'overrides':{'Voce':'Incrocio','Drop':'Accento','foo':'invalid'}}
        d=Director(validate(p)['director']);self.assertEqual(d.style,'Dinamico');self.assertEqual(d.offset,-.04);self.assertEqual(d.overrides,{'Voce':'Incrocio','Drop':'Accento'})
