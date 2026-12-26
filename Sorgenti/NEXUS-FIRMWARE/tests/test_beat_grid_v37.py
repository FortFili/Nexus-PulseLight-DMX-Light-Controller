"""Beat grid must lock onto the kick even with loud irregular noise (no hardware)."""
import unittest
import numpy as np
import nexus.director as D
from nexus.config import DEFAULT


def noisy_track(T=30,seed=5):
    rate=16000;rng=np.random.default_rng(seed);pcm=np.zeros(rate*T,np.float32)
    kicks=[.3+i*.5 for i in range(int((T-.6)/.5))]
    for k in kicks:
        n=int(.12*rate);t=np.arange(n)/rate;i=int(k*rate)
        pcm[i:i+n]+=(np.sin(2*np.pi*55*t)*np.exp(-t*25)*.5).astype(np.float32)
    for _ in range(220):
        k=rng.uniform(.5,T-.5);n=int(.05*rate);i=int(k*rate);tt=np.arange(n)/rate
        pcm[i:i+n]+=((rng.standard_normal(n)*.6+np.sin(2*np.pi*rng.uniform(200,900)*tt)*.5)*np.exp(-tt*60)).astype(np.float32)
    return pcm,rate,np.array(kicks)


class BeatGridV37(unittest.TestCase):
    def grade(self,grid):
        pcm,rate,kicks=noisy_track();old=D.USE_BEAT_GRID;D.USE_BEAT_GRID=grid
        try:score=D.build_score(pcm,rate,'x',DEFAULT['audio'])
        finally:D.USE_BEAT_GRID=old
        st=np.array([c.start for c in score.cues if c.effect!='Rincorsa']);half=kicks+.25
        good=np.mean([min(abs(st-k).min(),abs(st-(k+.25)).min())<=.045 for k in kicks])
        bad=np.mean([min(abs(kicks-s).min(),abs(half-s).min())>.06 for s in st])
        return good,bad
    def test_grid_locks_to_kick_and_beats_plain_detector(self):
        g_good,g_bad=self.grade(True);o_good,o_bad=self.grade(False)
        self.assertGreaterEqual(g_good,.95);self.assertLessEqual(g_bad,.05)
        self.assertGreater(g_good,o_good);self.assertLess(g_bad,o_bad)
    def test_silence_and_noise_without_tempo_make_no_grid(self):
        rng=np.random.default_rng(2)
        self.assertEqual(D.track_beats(np.zeros(3000),np.zeros(3000),.01),([],[]))
        beats,_=D.track_beats(np.abs(rng.standard_normal(3000))*.01,np.abs(rng.standard_normal(3000))*.01,.01)
        self.assertLess(len(beats),12)

if __name__=='__main__':unittest.main()
