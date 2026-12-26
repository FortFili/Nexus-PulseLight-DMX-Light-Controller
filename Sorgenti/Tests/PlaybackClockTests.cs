using PulseLight.Core;

static class PlaybackClockTests
{
    public static void Run(Action<bool,string> check,ConcertScore score)
    {
        check(TimecodeQuality.PollDelayMs(0)==20&&TimecodeQuality.PollDelayMs(7)==13&&TimecodeQuality.PollDelayMs(25)==1,"1.8 cadence includes request time");
        check(TimecodeQuality.PollDelayMs(double.NaN)==20,"1.8 invalid cadence fallback");
        for(int i=0;i<100;i++){double b=i*.137;double sum=Enumerable.Range(0,5).Sum(x=>BeatColorRelay.Weight(b,x,5,false));check(Math.Abs(sum-1)<1e-8,"1.8 continuous color relay sum");}
        check(BeatColorRelay.Weight(0,0,5,false)==1&&BeatColorRelay.Weight(1,1,5,false)==1&&BeatColorRelay.Weight(0,4,5,true)==1,"1.8 ordered relay");
        var relayRig=Show.Default();var relayBefore=relayRig.Fixtures.Select(f=>f.Copy()).ToArray();var storyboard=EditorialScore.Compose(score,"relay-test");
        foreach(var cue in storyboard.Cues.Take(20))BeatColorRelay.Apply(score,relayRig.Fixtures,cue.Start,relayRig.Music,cue);
        check(relayRig.Fixtures.Zip(relayBefore).All(p=>p.First.Intensity==p.Second.Intensity&&p.First.Pan==p.Second.Pan&&p.First.Tilt==p.Second.Tilt&&p.First.White==p.Second.White&&p.First.Ring==p.Second.Ring),"1.8 relay never changes physical effect channels/dimmer");
        check(TimecodeQuality.Accept(20,10,5),"1.7 LAN normal sample accepted");
        check(!TimecodeQuality.Accept(251,0,0)&&!TimecodeQuality.Accept(220,40,15),"1.7 stale packets rejected incl UI delay");
        check(!TimecodeQuality.Accept(double.NaN,0,0)&&!TimecodeQuality.Accept(-1,0,0),"1.7 invalid age rejected");
        check(Math.Abs(TimecodeQuality.PositionAtReceipt(10,1,20)-10.02)<1e-8&&TimecodeQuality.PositionAtReceipt(10,0,20)==10,"1.7 age compensation play/pause");
        check(!new MusicSettings().AdaptivePhraseFade,"1.7 classic color timing default");
        var c=new PlaybackClock();
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
        check(!c.Observe(0,10,1,.02)&&Near(c.Position(0),10.01),"1.1 timecode initial RTT");
        double last=c.Position(.05);
        check(!c.Observe(.05,10.02,1,0)&&Near(c.Position(.05),last),"1.1 negative jitter no rewind");
        check(c.Position(.06)>last&&c.Position(.06)<last+.01,"1.1 gradual negative correction");
        last=c.Position(.10);
        check(!c.Observe(.10,10.13,1,0)&&Near(c.Position(.10),last),"1.1 positive jitter no jump");
        check(c.Position(.11)>last+.01,"1.1 gradual positive correction");
        check(c.Observe(.15,45,1,0)&&Near(c.Position(.15),45),"1.1 large jump resync");
        c.Reset();c.Observe(1,9,0,.03);
        check(Near(c.Position(1.3),9),"1.1 pause freezes clock");
        c.Reset();c.Observe(2,20,2,.02);
        check(Near(c.Position(2.1),20.22)&&Near(c.Position(4),20.82),"1.1 speed and bounded extrapolation");
        check(c.Observe(4,24,2,0)&&Near(c.Position(4),24),"1.1 delayed samples resync");
        c.Reset();c.Observe(0,0,1,0);last=0;
        bool monotonic=true;var random=new Random(110);
        for(int i=1;i<=2000;i++){
            double now=i*.035;
            double measured=Math.Max(0,now+(random.NextDouble()-.5)*.045);
            monotonic &= !c.Observe(now,measured,1,0)&&c.Position(now)>=last;
            last=c.Position(now);
        }
        check(monotonic&&Math.Abs(last-70)<.06,"1.1 2000 jitter samples no rewind or drift");
        check(Enumerable.Range(0,100).All(i=>{double bpm=TempoReadout.LocalBpm(score,i*score.Duration/100);return double.IsFinite(bpm)&&bpm>0;}),"1.1 local tempo valid throughout score");
        check(!c.CanPredict(71)&&c.CanPredict(70.1),"1.8 prediction expiry distinct from disconnect watchdog");
        check(PlaybackClock.MaxPrediction<PlaybackClock.MaxAge,"1.1 existing clock expiry guard");
    }
}
