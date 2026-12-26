using PulseLight.Core;

internal static class PulseSequenceTests {
    public static void Run(ConcertScore score){
        static void Expect(bool ok,string msg){if(!ok)throw new Exception("Pulse 2.3.8: "+msg);}
        var shutters=StrobeTrack.ComposeBursts(score);
        var lane=PulseSequence.Compose(score,shutters);
        var steps=lane.Steps;
        Console.WriteLine($"PULSE 2.3.9: {score.Duration:0.0}s, {steps.Count} DMX steps, {steps.Select(x=>x.Motif).Distinct().Count()} motifs, {steps.Count(x=>x.Flash)} accents, {steps.Count(x=>x.Burst)} extra shutter windows, {shutters.Cues.Count} planned.");
        Expect(steps.Count>=36&&steps.Select(x=>x.Motif).Distinct().Count()>=4,"sparse FX lane");
        Expect(steps.Count>PulseSequence.Compose(score,shutters,75).Steps.Count,"pace ignored");
        Expect(lane.At(-.1)==null&&lane.At(score.Duration)==null,"seek outside score");
        double last=0;
        foreach(var step in steps){
            Expect(step.Start>=last-1e-6&&step.End>step.Start&&lane.At((step.Start+step.End)/2)==step,"cue lookup");
            if(step.Burst)Expect(shutters.FreeBetween(step.Start-.16,step.Start+.34),"collision");
            last=step.End;
        }
        foreach(var motif in Enum.GetValues<PulseMotif>())
            for(int count=1;count<=7;count++)
                Expect(Enumerable.Range(0,count).All(i=>Enumerable.Range(0,2*count).Any(t=>
                    PulseSequence.Lit(motif,t,i,count))),"unreachable PAR "+motif);
        Expect(Enum.GetValues<PulseMotif>().Length==28,"pattern count");
        var electronic=PulseSequence.Compose(score,shutters,200,MusicStyle.Club);
        var quietLane=PulseSequence.Compose(score,shutters,200,MusicStyle.Chill);
        Expect(!electronic.Steps.Select(x=>x.Motif).SequenceEqual(quietLane.Steps.Select(x=>x.Motif)),"character ignored");
        var dropBanks=new[]{.25,.55,.90}.Select(strength=>PulseArrangement.Choose(
            MusicalCharacter.Electronic,MusicSection.Drop,0,0,strength)).Distinct();
        Expect(dropBanks.Count()==3,"drop tiers");
        Expect(PulseArrangement.Choose(MusicalCharacter.Groove,MusicSection.Drop,0,0,.8)!=
            PulseArrangement.Choose(MusicalCharacter.Groove,MusicSection.Drop,0,1,.8),"repeated drop");
        Expect(PulseArrangement.Accent(MusicalCharacter.Electronic,MusicSection.Build,.8,2,true,true)&&
            !PulseArrangement.Accent(MusicalCharacter.Electronic,MusicSection.Break,.8,2,true,true),"build vs break");
        var show=Show.Default();
        var cfg=show.Music;
        cfg.PulseRhythmStrobe=true;cfg.Intensity=65;cfg.MotionPreferred=true;cfg.MotionRange=0;
        var heads=show.Fixtures.Where(f=>f.Moving).ToList();
        var origin=heads.Select(f=>(f.Pan,f.Tilt)).ToArray();
        var frame=new DigitalMusicFrame(5,.85,.82,.6,.7,10,false,true){Tempo=120,LastBeatAt=5};
        DigitalMusicLooks.Dmx(show.Fixtures,frame,cfg,true);
        Expect(heads.Select(f=>(f.Pan,f.Tilt)).SequenceEqual(origin),"zero motion range");
        var live=PulseSequence.Live(frame,5,"Techno",200);
        Expect(Math.Abs(live.End-live.Start-.125)<1e-6,"subdivision");
        var pars=show.Fixtures.Where(f=>!f.Moving).ToList();
        PulseSequence.Apply(show.Fixtures,cfg,live with{Motif=PulseMotif.Solo},5);
        Expect(pars.Count(f=>f.Intensity>=40)==1&&pars.All(f=>f.Intensity<=cfg.Intensity),"solo level");
        foreach(var motif in Enum.GetValues<PulseMotif>()){
            cfg.PulseOverride=motif;
            var scene=show.Fixtures.Select(f=>f.Copy()).ToList();
            PulseSequence.Apply(scene,cfg,live,5.02);
            Expect(scene.Where(f=>!f.Moving).All(f=>f.Intensity>=0&&f.Intensity<=cfg.Intensity),"preset limit");
            Expect(scene.Where(f=>f.Moving).Select(f=>(f.Pan,f.Tilt)).SequenceEqual(origin),"head isolation");
        }
        cfg.PulseOverride=null;
        var gate=new DigitalAccent();
        gate.Observe(frame,5);
        var hit=gate.Current??throw new Exception("impact not captured");
        var opts=new StrobeOptions(true,35,32,StrobeTarget.Spatial,StrobeColor.Scene,false,[]);
        Dictionary<int,StrobeValue> Commands(double t)=>PulseSequence.AccentCommands(show.Fixtures,cfg,opts,hit,t);
        var commands=Commands(5.04);
        var dmx=DmxUniverse.Frame(show.Fixtures,false,false,commands);
        Expect(commands.Count==2&&pars.Count(f=>dmx[f.Address+4]==32)==2,"pair shutter");
        Expect(heads.All(f=>dmx[f.Address+4]==0),"unconfirmed head");
        var black=DmxUniverse.Frame(show.Fixtures,true,false,commands);
        Expect(pars.All(f=>black[f.Address+4]==0),"blackout");
        Expect(Commands(hit.End).Count==0,"expiry");
        cfg.PulseRhythmStrobe=false;Expect(Commands(5.04).Count==0,"drop only");
        gate.Observe(frame,5.30);Expect(gate.Current==null,"replay");
        gate.Observe(frame with{Beats=14,Seconds=7},7);
        cfg.PulseRhythmStrobe=true;
        var next=PulseSequence.AccentCommands(show.Fixtures,cfg,opts,gate.Current!.Value,7);
        Expect(!next.Keys.ToHashSet().SetEquals(commands.Keys),"same PAR after 4 beats");
        gate.Reset();gate.Observe(frame,5.5);Expect(gate.Current==null,"stale frame");
        gate.Observe(frame with{Impact=false,LastImpactAt=5,ImpactEnergy=.85},5.05);
        Expect(gate.Current!=null,"short hit missed");
        var quiet=frame with{Quiet=true,Impact=false};
        gate.Observe(quiet,5.06);
        DigitalMusicLooks.Dmx(show.Fixtures,quiet,cfg,true);
        Expect(gate.Current==null&&show.Fixtures.All(f=>f.Intensity==0),"silence");
    }
}
