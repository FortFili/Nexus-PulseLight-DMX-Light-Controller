import copy,json,time,unittest
from dataclasses import replace
from unittest.mock import patch
from nexus.audio import Frame
from nexus.config import DEFAULT
from nexus.desk import Desk
from nexus.director import Director,Score,Cue,motif,MOTIFS
from nexus.director_queue import prepare_one
from nexus.pulse_client import Clock,Track,queue_tracks

class Regression(unittest.TestCase):
    def test_every_nonblackout_motif_covers_six_outputs(self):
        for name in MOTIFS:
            if name=='Blackout':continue
            union=0
            for i in range(120):union|=motif(name,i)
            self.assertEqual(union,63,name)
    def test_silence_between_beats_does_not_restart_chase(self):
        d=Director({'overrides':{'Ritmo':'Giro singolo'}});d.start('Live');masks=[]
        for i in range(6):
            t=10+i*.5
            masks.append(d.render(t+.01,Frame(at=t,energy=.6,bpm=120,last_beat=t))[0])
            self.assertEqual(d.render(t+.25,Frame(at=t+.24,quiet=True)),(0,False))
        self.assertEqual(masks,[1,2,4,8,16,32])
    def test_physical_patch_and_mobile(self):
        class Audio:
            frame=Frame()
            def select(self,*a):pass
            def close(self):pass
        p=copy.deepcopy(DEFAULT);p['patch']=[5,4,3,2,1,0];p['extra_fx']=False;p['source']='pc:default'
        d=Desk(p,{},Audio());d.arm();d.show.select('Regia',0);d.director.start('Live');d.director.overrides={'Ritmo':'Giro singolo'}
        t=time.monotonic()
        for i in range(6):
            now=t+i*.5;d.audio.frame=Frame(at=now,energy=.6,bpm=120,last_beat=now)
            with patch('nexus.desk.time.monotonic',return_value=now+.01):d.tick()
            self.assertEqual(d.link.key_mask,1<<(5-i));self.assertEqual(d.link.mobile_key_mask,1)
            self.assertEqual(d.display_relay_mask,1<<(5-i))
        d.off();self.assertEqual(d.link.key_mask,0);self.assertEqual(d.link.mobile_key_mask,0)
    def test_queue_decode_and_switch(self):
        self.assertEqual([x.id for x in queue_tracks({'nextTrack':{'id':'b'},'upcoming':[{'id':'a'},{'id':'b'},{'id':'c'}]},'a')],['b','c'])
        d=Director();d.reset_cache(('session',1));d.store_score(Score('a',[Cue(0,.2,'Ritmo','Onda',3)],2));d.store_score(Score('b',[Cue(0,.2,'Ritmo','Onda',48,True)],2));d.start('Timecode')
        c=Clock(track_id='a',playing=True,received=10,duration=2,analysis=True)
        self.assertEqual(d.render(10.01,Frame(),c),(3,False))
        self.assertEqual(d.render(10.01,Frame(),replace(c,track_id='b',instance=2)),(48,True))
        self.assertEqual(d.render(10.01,Frame(),replace(c,track_id='b',analysis=False)),(0,False))
        d.reset_cache(('session',2));self.assertEqual(d.render(10.01,Frame(),c),(0,False))
    def test_prepare_opt_in_and_export(self):
        class Client:
            epoch=1;host='127.0.0.1';port=18765;_token='test'
            def __init__(self):self.calls=[];self.status='NOT_DOWNLOADED'
            def request(self,path,**kw):
                self.calls.append((path,kw));return 200,{},json.dumps({'tracks':[{'id':'b','download':self.status}]}).encode()
        c=Client();args=(c,'b',{},'Automatico',.18,{})
        self.assertEqual(prepare_one(*args),('Da scaricare',None));self.assertEqual(len(c.calls),1)
        self.assertEqual(prepare_one(*args,True),('Download in coda',None));self.assertEqual(c.calls[-1][1]['method'],'POST');self.assertEqual(c.calls[-1][0],'/v1/prepare?id=Yg')
        c.status='DOWNLOADED';score=Score('b',[],2)
        with patch('nexus.director_queue.analyze_track',return_value=score) as call:
            self.assertEqual(prepare_one(*args),('Pronto',score));self.assertEqual(call.call_args.kwargs['track_id'],'b')
    def test_hybrid_fallback_requires_real_pulse(self):
        d=Director();d.start('Ibrida');c=Clock(track_id='a',playing=True,received=10,analysis=True,audio=True,duration=2)
        f=Frame(at=10,energy=.7,last_beat=10,bpm=120)
        self.assertEqual(d.render(10.01,f,c,False),(0,False))
        self.assertNotEqual(d.render(10.01,f,c,True)[0],0)
        d.store_score(Score('a',[Cue(0,.2,'Ritmo','Onda',48,True)],2))
        self.assertEqual(d.render(10.01,f,c,True),(48,True))
        self.assertEqual(d.render(10.01,f,replace(c,playing=False),True),(0,False))
    def test_forecast(self):
        s=Score('a',[Cue(1,.2,'Ritmo','Onda',3),Cue(2,.2,'Drop','Accento',9)],4,[2])
        self.assertEqual(s.next_cue(1).start,2);self.assertEqual(s.next_drop(1),2);self.assertIsNone(s.next_drop(2))

class QueueGui(unittest.TestCase):
    def test_queue_page_with_prepared_tracks(self):
        import os,tempfile
        from pathlib import Path
        os.environ.setdefault('QT_QPA_PLATFORM','offscreen')
        try:
            from PySide6.QtWidgets import QApplication
        except ModuleNotFoundError:self.skipTest('Qt non disponibile')
        from nexus.ui import Window
        from nexus.audio import AudioEngine
        app=QApplication.instance() or QApplication([])
        profile=copy.deepcopy(DEFAULT);profile['source']='esp:audio'
        with tempfile.TemporaryDirectory() as tmp,patch('nexus.ui.PROFILE',Path(tmp)/'profile.json'),patch('nexus.ui.devices',return_value=[]):
            desk=Desk(profile,{},AudioEngine(profile['audio']));window=Window(desk)
            try:
                window.goto(8);page=window.director_panel;page.auto_queue.setChecked(False)
                now=time.monotonic();client=page.client
                client.clock=Clock(track_id='a',title='Primo',received=now,analysis=True,duration=4,upcoming=(Track('b','Secondo'),))
                desk.director.reset_cache(page.cache_signature());desk.director.store_score(Score('a',[Cue(1,.2,'Ritmo','Onda',3)],4))
                page.last_refresh=0;page.last_queue_refresh=0;page.refresh(now)
                self.assertEqual(page.queue.rowCount(),2);self.assertEqual(page.queue.item(0,1).text(),'Pronto');self.assertEqual(page.table.rowCount(),1)
                self.assertIn('Prossimo cue',page.forecast.text());self.assertEqual(page.mode.count(),3)
                window.show();app.processEvents();window.grab()
            finally:window.close();app.processEvents()
