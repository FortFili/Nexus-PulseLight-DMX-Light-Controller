"""Regressions for v3.8 digital beat-master with Pulse choreography.
No device drivers or hardware are accessed by these tests.
"""
import copy
import unittest
from dataclasses import replace
from unittest.mock import patch

from nexus.audio import Frame
from nexus.config import DEFAULT,validate
from nexus.director import Cue,Score,Director
from nexus.desk import Desk
from nexus.pulse_client import Clock


class PulseDigital38(unittest.TestCase):
    def score(self):
        return Score('track',[Cue(2.,.18,'Ritmo','Due cassoni',15,True),
                              Cue(2.5,.18,'Ritmo','Cascata larga',51,True),
                              Cue(7.,.20,'Suspense','Cassoni in sequenza',3),
                              Cue(8.,.20,'Drop','Accento totale',63,True),
                              Cue(8.5,.20,'Drop','Due cassoni',15,True)],10.,[8.])

    def clock(self,position=2.,received=100.):
        return Clock(track_id='track',instance=1,playing=True,received=received,
                     position=position,duration=10,analysis=True,audio=False)

    @staticmethod
    def heard(now,beat,quiet=False):
        return Frame(at=now,rms=.12,energy=.6,bpm=120.,last_beat=beat,
                     quiet=quiet,intensity=.82)

    def test_digital_events_drive_looks_and_never_repeat_stale_beats(self):
        d=Director({'timing':'Digitale','auto_strobe':False});d.start('Ibrida');d.store_score(self.score())
        m,mobile=d.render(100.,self.heard(100.,100.),self.clock(),True)
        self.assertNotEqual(m,0);self.assertEqual(d.count,1)
        self.assertTrue(mobile)
        self.assertNotEqual(d.render(100.06,self.heard(100.06,100.),self.clock(),True)[0],0)
        self.assertEqual(d.count,1)
        self.assertEqual(d.render(100.28,self.heard(100.28,100.),self.clock(),True),(0,False))
        new=d.render(100.5,self.heard(100.5,100.5),self.clock(2.5),True)
        self.assertEqual(d.count,2);self.assertNotEqual(new[0],0)
        self.assertEqual(d.render(100.51,self.heard(100.51,100.5),replace(self.clock(2.5),playing=False),True),(0,False))
        self.assertTrue(all(c.mask<=63 for c in d.score_for('track').cues))

    def test_timecode_fallback_when_wasapi_unavailable(self):
        d=Director({'timing':'Digitale'});d.start('Ibrida');d.store_score(self.score())
        self.assertEqual(d.render(100.01,Frame(),self.clock(),True),(15,True))
        self.assertIn('WASAPI non disponibile',d.engine)

    def test_sync_must_be_real_bounded_and_only_matching_events(self):
        d=Director({'timing':'Digitale'});d.start('Ibrida');s=self.score()
        for i in range(10):
            at=100+i*.5
            pos=2.+i*.5
            d.digital_sync(s,at,self.heard(at,at),pos+.08)
        self.assertLessEqual(abs(d.digital_offset),.09)
        previous=d.digital_hits
        d.digital_sync(s,110.,Frame(at=109.,last_beat=109.),10.)
        self.assertEqual(previous,d.digital_hits)

    def test_silence_with_valid_wasapi_frame_does_not_fall_back_to_score(self):
        d=Director({'timing':'Digitale'});d.start('Ibrida');d.store_score(self.score())
        sound=Frame(at=100.,rms=0.,energy=0.,quiet=True)
        self.assertEqual(d.render(100.,sound,self.clock(),True),(0,False))
        self.assertEqual(d.section,'Attesa battiti audio digitale')

    def test_prepared_drop_fog_needs_an_observed_digital_attack(self):
        d=Director({'timing':'Digitale'});d.start('Ibrida');d.store_score(self.score())
        stale=self.heard(100.,99.50)
        d.render(100.,stale,self.clock(7.90),True)
        self.assertIsNone(d.drop_event)
        d.render(100.12,self.heard(100.12,99.50),self.clock(7.90),True)
        self.assertIsNone(d.drop_event)
        d.render(100.17,self.heard(100.17,100.17),self.clock(7.90),True)
        self.assertIsNotNone(d.drop_event)
        d.render(100.18,self.heard(100.18,100.17),self.clock(7.90),True)
        self.assertIsNone(d.drop_event)

    def test_auto_strobe_only_when_requested_and_fog_extra_never_in_mask(self):
        d=Director({'auto_strobe':True})
        self.assertEqual(d._accent(15,False,'Drop',1,'Due cassoni'),(15,False))
        self.assertEqual(d._accent(3,False,'Drop',2,'Due cassoni'),(63,True))
        self.assertLessEqual(d._accent(63,True,'Drop',3,'Accento totale')[0],63)
        quiet=Director({'auto_strobe':False})
        self.assertEqual(quiet._accent(15,False,'Drop',2,'Due cassoni'),(15,False))

    def test_config_persists_digital_source_and_strobe(self):
        p=copy.deepcopy(DEFAULT)
        p['director'].update(timing='Pulse',auto_strobe=False)
        v=validate(p)['director']
        self.assertEqual(v['timing'],'Pulse')
        self.assertFalse(v['auto_strobe'])
        self.assertEqual(Director(v).settings()['timing'],'Pulse')
        p['director']['timing']='unknown'
        self.assertEqual(validate(p)['director']['timing'],'Digitale')

    def test_held_strobe_overrides_paused_pulse_and_mobile_group(self):
        class Audio:
            frame=Frame()
            pulse_client=type('P',(),{'clock':Clock()})()
            def select(self,*args):pass
            def close(self):pass
        p=copy.deepcopy(DEFAULT);p.update(source='pc:pulse',fog_music=False)
        d=Desk(p,{},Audio());d.arm()
        d.show.select('Regia',100.);d.director.start('Ibrida');d.show.strobe=True;d.show.strobe_at=100.
        with patch('nexus.desk.time.monotonic',return_value=100.),patch('nexus.desk.time.sleep',create=True):
            d.tick()
        self.assertEqual(d.link.key_mask&63,63)
        self.assertEqual(d.link.mobile_key_mask&1,1)
        self.assertEqual(d.link.key_mask&192,0)
        d.show.strobe=False
        with patch('nexus.desk.time.monotonic',return_value=100.50):
            d.tick()
        self.assertEqual(d.link.key_mask&63,0)

if __name__=='__main__':unittest.main()
