"""Timecode smoothing and onset compensation (no network, no hardware)."""
import random,statistics,unittest
from nexus.pulse_client import Clock,ClockSmoother
from nexus.director import ONSET_LATENCY


def sample(t,jitter,track='a',seek=0):
    # true player position = t; arrival jittered by +-jitter seconds
    arrival=t+jitter
    return Clock(track_id=track,instance=1,seek=seek,position=t,duration=300.,speed=1.,playing=True,received=arrival),arrival


class ClockSyncV36(unittest.TestCase):
    def test_smoother_cuts_http_jitter(self):
        # True player position = local time - 100. Each sample is wrong by a
        # random +-30 ms (asymmetric HTTP delay); lower-RTT samples are exact-ish.
        random.seed(3);sm=ClockSmoother();raw=[];smooth=[]
        for i in range(300):
            end=1000+i*.05;err=random.uniform(-.03,.03)
            c=Clock(track_id='a',instance=1,position=end-100+err,duration=900.,speed=1.,playing=True,received=end)
            out=sm.update(c,abs(err)+.001,end)
            if i>30:raw.append(err);smooth.append(out.position-(end-100))
        self.assertLess(statistics.pstdev(smooth),statistics.pstdev(raw)*.4)
        self.assertLess(max(abs(v) for v in smooth),.012)
    def test_reset_on_seek_and_big_jump(self):
        sm=ClockSmoother();c,end=sample(5.,0.);sm.update(c,.001,end)
        c2,end2=sample(5.05,0.);out=sm.update(Clock(**{**c2.__dict__,'position':60.}),.001,end2)
        self.assertAlmostEqual(out.position,60.,places=3)
        c3,end3=sample(61.,0.,seek=1);out=sm.update(Clock(**{**c3.__dict__,'position':61.}),.001,end3)
        self.assertAlmostEqual(out.position,61.,places=3)
    def test_paused_clock_untouched(self):
        sm=ClockSmoother();c=Clock(track_id='a',position=12.,playing=False,received=1.)
        self.assertEqual(sm.update(c,.001,1.).position,12.)
    def test_onset_latency_constant_is_small_and_positive(self):
        self.assertTrue(.01<=ONSET_LATENCY<=.04)

if __name__=='__main__':unittest.main()
