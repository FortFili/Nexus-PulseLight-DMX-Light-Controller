"""Independent regressions for prepared choreography, CH7 isolation and clock."""
import copy,json,threading,time,unittest
from dataclasses import replace
from types import SimpleNamespace
from unittest.mock import patch
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
import numpy as np
from nexus.audio import Frame
from nexus.config import DEFAULT
from nexus.director import build_score,Score,Cue,Director
from nexus.desk import Desk
from nexus.pulse_client import Clock,PulseClient


class Choreography(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        rate=16000;t=np.arange(rate*15)/rate
        beats=np.exp(-((t%.5)/.08)**2)
        mid=.06*np.sin(2*np.pi*440*t)*(.3+.7*beats)
        low=np.sin(2*np.pi*65*t)*(.25+.75*beats)
        cls.score=build_score((mid+np.where(t<4,.22,np.where(t<8,.006,.28))*low).astype(np.float32),rate,'a',DEFAULT['audio'])
        cls.negatives=[build_score(x.astype(np.float32),rate,name,DEFAULT['audio']) for name,x in (
            ('steady',mid+.2*low),('isolated',mid+.3*np.sin(2*np.pi*65*t)*(abs(t-8)<.06)),('silent intro',np.where(t<8,0,.2*low)))]
    def test_prepared_track_choreography(self):
        s=self.score;self.assertEqual(len(s.drops),1);self.assertAlmostEqual(s.drops[0],8.,delta=.10)
        build=[c for c in s.cues if c.section=='Suspense']
        self.assertGreaterEqual(len(build),6)
        self.assertEqual([c.mask for c in build[:5]],[3,12,48,3,12])
        self.assertIn(63,[c.mask for c in build[-4:]])  # anticipazione progressiva dei cassoni
        self.assertTrue(all(not c.mobile for c in build))
        c=s.cue_at(s.drops[0]);self.assertEqual((c.mask,c.mobile,c.effect),(63,True,'Accento totale'))
        full=[c.start for c in s.cues if c.mask==63]
        self.assertTrue(all(b-a>=.45 for a,b in zip(full,full[1:])))  # v3.7: grid/onset shifts of ~10-20 ms
        self.assertTrue(all(0<=c.mask<=63 for c in s.cues))
    def test_no_false_drops(self):
        for s in self.negatives:self.assertEqual(s.drops,(),s.track_id)
    def test_drop_event_is_crossed_not_repeated_or_seeked(self):
        d=Director();d.start('Timecode');d.store_score(self.score)
        c=Clock(track_id='a',instance=1,playing=True,received=100,position=7.90,duration=15,analysis=True)
        d.render(100,Frame(),c);self.assertIsNone(d.drop_event)
        d.render(100.12,Frame(),c);self.assertIsNotNone(d.drop_event)
        d.render(100.13,Frame(),c);self.assertIsNone(d.drop_event)
        d.render(100.14,Frame(),replace(c,playing=False));self.assertFalse(d.fog_valid)
        seek=replace(c,seek=1,position=8.02,received=100.15)
        d.render(100.15,Frame(),seek);self.assertIsNone(d.drop_event)
        # New instance and seek into a drop are not events either.
        d.render(100.16,Frame(),replace(seek,instance=2,received=100.16));self.assertIsNone(d.drop_event)
        d.render(101.,Frame(),seek);self.assertFalse(d.fog_valid)
    def make_desk(self,mode='Corta',enabled=True):
        class Audio:
            frame=Frame()
            pulse_client=SimpleNamespace(clock=Clock())
            def select(self,*a):pass
            def close(self):pass
        p=copy.deepcopy(DEFAULT);p.update(source='pulse:api',fog_music=enabled,fog_remote_confirmed=True,
            fog_music_length=mode,extra_fx=True,mobile_extra_fx=True)
        d=Desk(p,{},Audio());d.arm();d.show.select('Regia',100);d.director.start('Timecode');d.director.store_score(self.score)
        return d
    def test_physical_commands_and_fog_corta_lunga(self):
        for mode,duration in [('Corta',1.),('Lunga',5.)]:
            with self.subTest(mode=mode),patch('nexus.desk.time.monotonic') as clock:
                clock.return_value=100.;d=self.make_desk(mode)
                c=Clock(track_id='a',instance=1,playing=True,received=100,position=7.90,duration=15,analysis=True)
                d.audio.pulse_client.clock=c;d.tick()
                self.assertEqual(d.link.states['relay'].fogmax,1200 if mode=='Corta' else 5000)
                self.assertEqual(d.link.fog_to,0)
                clock.return_value=100.12;d.tick()
                self.assertEqual(d.link.key_mask,63);self.assertEqual(d.link.mobile_key_mask,1)
                self.assertAlmostEqual(d.link.fog_to,100.12+duration)
                self.assertTrue(d.link.states['relay'].mask&64)
                self.assertFalse(d.link.key_mask&192)
                clock.return_value=100.13;d.tick();self.assertAlmostEqual(d.link.fog_to,100.12+duration)
                d.audio.pulse_client.clock=replace(c,playing=False,received=100.14)
                clock.return_value=100.14;d.tick()
                self.assertEqual(d.link.key_mask,0);self.assertEqual(d.link.mobile_key_mask,0)
                self.assertEqual(d.link.fog_to,0);self.assertFalse(d.link.states['relay'].mask&64)
    def test_disabled_fog_and_no_extra_output(self):
        with patch('nexus.desk.time.monotonic') as clock:
            clock.return_value=100.;d=self.make_desk(enabled=False)
            c=Clock(track_id='a',instance=1,playing=True,received=100,position=7.90,duration=15,analysis=True)
            d.audio.pulse_client.clock=c;d.tick();clock.return_value=100.12;d.tick()
            self.assertEqual(d.link.key_mask,63);self.assertEqual(d.link.mobile_key_mask,1)
            self.assertEqual(d.link.fog_to,0)
    def test_cooldown_does_not_trigger_late(self):
        with patch('nexus.desk.time.monotonic') as clock:
            clock.return_value=100.;d=self.make_desk()
            c=Clock(track_id='a',instance=1,playing=True,received=100,position=7.90,duration=15,analysis=True)
            d.audio.pulse_client.clock=c;d.tick();d.link.cool_to=100.3
            clock.return_value=100.12;d.tick();self.assertEqual(d.link.fog_to,0)
            clock.return_value=100.35;d.tick();self.assertEqual(d.link.fog_to,0)


class IndependentClock(unittest.TestCase):
    def test_pcm_permission_error_does_not_interrupt_timecode(self):
        hits=[];started=time.monotonic()
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*a):pass
            def do_GET(self):
                self.assert_auth=self.headers.get('Authorization')=='Bearer test'
                if not self.assert_auth:self.send_error(401);return
                if self.path=='/v1/info':raw=b'{"protocol":1}'
                elif self.path=='/v1/state':
                    raw=json.dumps(dict(protocol=1,track={'id':'a'},instance=1,seekRevision=0,positionMs=int((time.monotonic()-started)*1000),durationMs=30000,speed=1.,status='playing',sampledMonotonicNs=str(time.monotonic_ns()),sampleAgeMs=0,audioStreamId='stream',analysisEnabled=True,remote=False,crossfade=False)).encode()
                elif self.path.startswith('/v1/audio?'):
                    hits.append(self.path);self.send_error(403);return
                else:self.send_error(404);return
                self.send_response(200);self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler)
        threading.Thread(target=server.serve_forever,daemon=True).start();c=PulseClient();c.want_pcm=True
        try:
            c.connect('127.0.0.1',server.server_port,'test')
            deadline=time.monotonic()+2
            while (not c.clock.track_id or not hits) and time.monotonic()<deadline:time.sleep(.02)
            first=c.clock.position;time.sleep(.65)
            self.assertTrue(hits);self.assertTrue(c.clock.fresh(time.monotonic()));self.assertGreater(c.clock.position,first+.25)
            self.assertIn('403',c.pcm_status);self.assertEqual(c.clock.track_id,'a')
        finally:c.close();server.shutdown();server.server_close()
