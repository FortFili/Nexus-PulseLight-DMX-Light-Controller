"""Independent physical-timing regressions: no real relays energized."""
import unittest
from types import SimpleNamespace
from nexus.relay_guard import RelayStageGuard
from nexus.director import compose_score


def music(t):
    return SimpleNamespace(bpm=120,quiet=False,energy=.7,last_drop=-1e9,
                           last_beat=t,last_accent=t,building=False,suspense=False,
                           vocal=0,intensity=.75)


class RelayGuardV33(unittest.TestCase):
    def test_micro_cue_stays_on_while_mechanical_relay_is_energised(self):
        g=RelayStageGuard('Prudente')
        self.assertEqual(g.update(10,63,True),(63,True))
        self.assertEqual(g.update(10.185,0,False),(63,True))
        self.assertEqual(g.update(10.44,0,False),(63,True))
        self.assertEqual(g.update(10.46,0,False),(0,False))
        # A new command cannot re-energise a coil while it is recovering.
        self.assertEqual(g.update(10.7,63,True),(0,False))
        self.assertEqual(g.update(12.05,63,True),(0,False))
        self.assertEqual(g.update(12.061,63,True),(63,True))
    def test_emergency_off_is_immediate_and_cannot_replay_queued_flash(self):
        g=RelayStageGuard('Prudente')
        self.assertEqual(g.update(1,63,True),(63,True))
        self.assertEqual(g.update(1.05,63,True,emergency=True),(0,False))
        self.assertEqual(g.update(1.15,63,True),(0,False))
        self.assertEqual(g.update(1.16,0,False),(0,False))
        self.assertEqual(g.update(2.66,0,False),(0,False))
        self.assertEqual(g.update(3.0,63,True),(63,True))
    def test_ch7_fog_and_ch8_extra_are_never_translated_from_music(self):
        g=RelayStageGuard('Prudente')
        for k in range(50):
            mask,mobile=g.update(k*.12,255,True)
            self.assertEqual(mask & ~63,0)
            self.assertIsInstance(mobile,bool)
    def test_buildup_latches_banks_and_drop_all_six(self):
        beats=[(i*.5,music(i*.5),True) for i in range(24)]
        score=compose_score('music',12.,beats,[],[(8.,music(8.),True)])
        g=RelayStageGuard('Prudente');frames=[]
        for step in range(1200):
            t=step*.01
            cue=score.cue_at(t)
            out,mobile=g.update(t,cue.mask if cue else 0,cue.mobile if cue else False,
                                preserve_build=5.55<=t<=8.55)
            frames.append((out,mobile))
        self.assertEqual(frames[800],(63,True))
        self.assertEqual(frames[750][0],63)
        self.assertEqual(frames[600][1],False)
        self.assertEqual(frames[875][0],0)  # eventually releases
    def test_each_channel_has_a_bounded_switch_rate(self):
        g=RelayStageGuard('Prudente');edges=[[] for _ in range(7)];previous=0
        for i in range(6001):
            now=i*.01
            commanded=63 if i%2 else 0
            mask,mobile=g.update(now,commanded,True if i%2 else False)
            full=mask|(64 if mobile else 0)
            for k in range(7):
                bit=1<<k
                if full&bit and not previous&bit:edges[k].append(now)
            previous=full
        for times in edges:
            self.assertTrue(all(b-a>=g.MIN_ON+g.MIN_OFF-.001 for a,b in zip(times,times[1:])))
            self.assertLessEqual(len(times),31)
    def test_piano_uses_nonzero_cue_and_handles_silence_without_phantom_ons(self):
        g=RelayStageGuard('Prudente')
        self.assertEqual(g.update(10,0),(0,False))
        self.assertEqual(g.update(11,15),(15,False))
        self.assertEqual(g.update(11.02,0),(15,False))
        self.assertEqual(g.update(11.5,0),(0,False))
        self.assertEqual(g.update(11.6,0),(0,False))


class RelayGuardV34(unittest.TestCase):
    def test_default_profile_follows_fast_beats(self):
        g=RelayStageGuard()
        self.assertEqual(g.profile,'Bilanciato')
        self.assertEqual(g.update(10,1),(1,False))
        self.assertEqual(g.update(10.09,0),(0,False))     # OFF after 80 ms
        self.assertEqual(g.update(10.15,1),(0,False))     # contact recovery 120 ms
        self.assertEqual(g.update(10.22,1),(1,False))     # next beat 200 ms later
    def test_default_delivers_most_of_a_fast_score(self):
        beats=[(i*.25,music(i*.25),True) for i in range(1,80)]
        score=compose_score('music',22.,beats,[],[])
        def run(profile):
            g=RelayStageGuard(profile);hits=0;prev=0
            for step in range(2200):
                t=step*.01;cue=score.cue_at(t)
                out,mob=g.update(t,cue.mask if cue else 0,cue.mobile if cue else False)
                full=out|(64 if mob else 0);hits+=bin(full&~prev).count('1');prev=full
            return hits
        old,new=run('Prudente'),run('Bilanciato')
        self.assertGreater(new,old*3)
    def test_profiles_switch_and_unknown_falls_back(self):
        g=RelayStageGuard('Veloce');self.assertEqual((g.MIN_ON,g.MIN_OFF),(.06,.10))
        g.set_profile('nope');self.assertEqual(g.profile,'Bilanciato')
    def test_mobile_group_uses_longer_limits(self):
        g=RelayStageGuard();on,off=g.limits(6);lon,loff=g.limits(0)
        self.assertGreater(on,lon);self.assertGreater(off,loff)
    def test_score_cues_leave_an_off_gap_between_overlapping_cues(self):
        beats=[(i*.25,music(i*.25),True) for i in range(1,60)]
        score=compose_score('music',16.,beats,[],[])
        for a,b in zip(score.cues,score.cues[1:]):
            if (a.mask&b.mask) and 'Suspense' not in (a.section,b.section):
                self.assertLessEqual(a.start+a.duration,b.start-.049)

class RelayGuardV35(unittest.TestCase):
    def test_chase_fill_raises_stage_rate_without_overcycling_a_relay(self):
        beats=[(i*.469,music(i*.469),True) for i in range(1,60)]
        score=compose_score('music',29.,beats,[],[])
        self.assertGreater(sum(c.effect=='Rincorsa' for c in score.cues),20)
        g=RelayStageGuard();prev=0;edges=[[] for _ in range(7)];req=hits=0;pr=0
        for k in range(2900):
            t=k*.01;c=score.cue_at(t);m=(c.mask if c else 0)|(64 if c and c.mobile else 0)
            req+=bin(m&~pr).count('1');pr=m
            o,mo=g.update(t,c.mask if c else 0,c.mobile if c else False);f=o|(64 if mo else 0)
            for b in range(7):
                if f>>b&1 and not prev>>b&1:edges[b].append(t)
            hits+=bin(f&~prev).count('1');prev=f
        self.assertGreater(hits,req*.95)
        self.assertTrue(all(b-a>=.20 for e in edges for a,b in zip(e,e[1:])))
    def test_no_chase_on_unstable_tempo(self):
        beats=[(t,music(t),True) for t in (0.,.50,1.31,1.60,2.44,2.8,3.54)]
        self.assertFalse(any(c.effect=='Rincorsa' for c in compose_score('u',5.,beats,[],[]).cues))

if __name__=='__main__':unittest.main()
