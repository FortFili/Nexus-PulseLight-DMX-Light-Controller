namespace PulseLight.Core;

public enum PulseMotif { Solo, Bounce, Mirror, Relay, Split, Tunnel, Comet, Zigzag, Impact, Breath, Wave, Sunrise, Tide, Orbit, Duet, Counter, Steps, Skip, Blade, Shards, Fan, Iris, Wake, Triplet, Pendulum, Ripple, Cross, Echo }
public readonly record struct PulseStep(double Start,double End,PulseMotif Motif,int Index,
    double Energy,bool Flash,bool Burst){
    public bool Ensemble {get;init;}
    public int AccentIndex {get;init;}=-1;
}

// A separate DMX lane. Fixture indices follow the physical PAR order.
// Timing is in song seconds, so a seek cannot replay the missed events.
public sealed class PulseSequence {
    public IReadOnlyList<PulseStep> Steps {get;}
    PulseSequence(List<PulseStep> steps)=>Steps=steps.AsReadOnly();
    public PulseStep? At(double time){
        int lo=0,hi=Steps.Count;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(Steps[mid].Start<=time)lo=mid+1;else hi=mid;
        }
        return lo>0&&time<Steps[lo-1].End?Steps[lo-1]:null;
    }

    public static PulseSequence Compose(ConcertScore score,StrobeTrack shutters,int pace=200,MusicStyle style=MusicStyle.Adaptive,
        MusicalCharacter? measured=null){
        var character=PulseArrangement.Resolve(style,measured??MusicalIdentity.Analyze(score).Character);
        int dropNumber=-1,previousPhrase=-1,sectionStart=0;
        MusicSection lastSection=MusicSection.Listening;
        double strength=0;
        PulseMotif motif=PulseMotif.Solo;
        var steps=new List<PulseStep>();
        double previousBurstEnd=-10;
        int previousBar=-1,accentIndex=0;
        double period=60/Math.Clamp(score.Bpm,60,200);
        int beat=0;
        for(double start=0;start<score.Duration;beat++){
            int next=score.BeatIndex(start+.075)+1;
            double end=next<score.Beats.Count?score.Beats[next]:score.Duration;
            if(end-start>1.55*period||end<=start)end=start+period;
            end=Math.Min(end,score.Duration);
            var phrase=score.CueAt(start);
            var sample=score.SampleAt(start);
            var section=phrase.Section;
            bool drop=section==MusicSection.Drop;
            bool quietPart=section is MusicSection.Intro or MusicSection.Break;
            if(previousPhrase!=phrase.Phrase){
                if(lastSection!=section){
                    sectionStart=beat;
                    if(drop)dropNumber++;
                }
                strength=PulseArrangement.Strength(score,phrase);
                previousPhrase=phrase.Phrase;lastSection=section;
            }
            var attack=score.SampleAt(Math.Min(start+.045,end));
            bool strong=Math.Max(sample.Bass,attack.Bass)>.65||
                Math.Max(sample.Onset,attack.Onset)>.52||Math.Max(sample.Energy,attack.Energy)>.67;
            bool attackPeak=Math.Max(sample.Onset,attack.Onset)>.70;
            int localBeat=beat-sectionStart;
            int parts=quietPart?1:drop?(strength>=.46||strong?4:2):
                section==MusicSection.Build?(phrase.End-start<=4*period||strong?4:2):
                character==MusicalCharacter.Atmospheric?1:strong?4:2;
            parts=Math.Clamp((int)Math.Round(parts*pace/200.0),1,Math.Max(1,(int)Math.Floor((end-start)/.10+1e-6)));
            int bar=localBeat/4;
            if(localBeat==0||bar!=previousBar){
                var chosen=SongLighting.Arrange(phrase,character,bar,Math.Max(0,dropNumber),strength);
                if(steps.Count>0&&chosen==motif)
                    chosen=PulseArrangement.Choose(character,section,bar+1,Math.Max(0,dropNumber),strength);
                motif=chosen;previousBar=bar;
            }
            for(int k=0;k<parts;k++){
                double t=start+(end-start)*k/parts;
                double until=start+(end-start)*(k+1)/parts;
                var hit=score.SampleAt(t);
                if(PreparedAudioSilence.IsQuiet(score,t))continue;
                bool entry=drop&&score.IsDropStart(phrase.Phrase)&&t-phrase.Start<.16;
                bool flash=entry||!quietPart&&(k==0&&(strong||localBeat%4==0)||hit.Onset>.75);
                // Fill energetic gaps between planned DMX accents, never the fog lane.
                bool burst=k==0&&PulseArrangement.Accent(character,section,strength,localBeat,strong,attackPeak)&&
                    t-previousBurstEnd>=(drop||section==MusicSection.Build?.68:character==MusicalCharacter.Electronic?.82:1.2)&&until-t>=.1-1e-6&&
                    shutters.FreeBetween(t-StrobeTrack.BurstRestSeconds,t+.18+StrobeTrack.BurstRestSeconds);
                if(burst)previousBurstEnd=Math.Min(until,t+.18);
                steps.Add(new(t,until,entry?PulseMotif.Impact:motif,steps.Count,
                    Math.Clamp(.55*hit.Energy+.30*hit.Bass+.15*hit.Onset,0,1),flash,burst){AccentIndex=burst?accentIndex++:-1});
            }
            start=end;
        }
        return new(steps);
    }

    public static PulseStep Live(DigitalMusicFrame frame,double now,string style,int pace){
        double period=frame.Tempo>0?60/Math.Clamp(frame.Tempo,65,200):.5;
        int parts=style switch{
            "Techno" or "Breakbeat"=>4,"Minimal"=>2,
            "Trance" or "Melodico"=>2,_=>frame.Energy>.55?4:2};
        parts=Math.Clamp((int)Math.Round(parts*pace/200.0),1,Math.Max(1,(int)(period/.10)));
        double length=period/parts;
        double elapsed=frame.LastBeatAt>=0?Math.Max(0,now-frame.LastBeatAt):now;
        long sub=(long)Math.Floor(elapsed/length);
        int index=(int)((frame.Beats*parts+sub)%1000000);
        int bar=(int)((frame.Beats/4+sub/(parts*4))%8);
        var character=style switch{"Techno"=>MusicalCharacter.Electronic,"Breakbeat"=>MusicalCharacter.Groove,
            "Trance" or "Melodico"=>MusicalCharacter.Melodic,_=>MusicalCharacter.Mixed};
        var motif=style=="Minimal"?PulseMotif.Solo:PulseArrangement.Choose(character,
            frame.Energy>.74&&frame.Bass>.65?MusicSection.Drop:MusicSection.Groove,bar,bar/2,frame.Energy);
        double start=now-(elapsed-sub*length);
        return new(start,start+length,motif,index,frame.Energy,
            frame.Kick>.45||frame.Snare>.45||frame.Impact||frame.LastImpactAt>=0&&now-frame.LastImpactAt<.09,false);
    }

    public static Dictionary<int,StrobeValue> AccentCommands(IEnumerable<Fixture> fixtures,
        MusicSettings cfg,StrobeOptions options,PulseStep step,double now){
        if(!cfg.PulseRhythmStrobe||!step.Burst||now<step.Start||now>=step.End)return new();
        var rig=fixtures.ToArray();
        if(options.Target is StrobeTarget.Spatial or StrobeTarget.Hybrid){
            var pars=CinematicLayers.OrderPars(rig.Where(f=>!f.Moving&&f.MusicGain>0&&
                f.Role!=FixtureRole.Disabled),cfg.ParOrder);
            if(pars.Length==0)return new();
            int lead=(step.AccentIndex>=0?step.AccentIndex:step.Index)%pars.Length;
            int[] targets=step.Energy>.78&&pars.Length>1?
                [pars[lead].Id,pars[(lead+1)%pars.Length].Id]:[pars[lead].Id];
            options=options with{Target=StrobeTarget.Selection,Ids=targets};
        }
        var cue=new StrobeCue(step.Start,step.End,StrobeKind.Phrase,step.Index);
        if(cfg.AdaptiveStrobeColor)options=options with{Color=StrobeColor.White};
        return StrobeTrack.Commands(rig,options,cfg.Intensity,cue);
    }

    public static bool Lit(PulseMotif motif,int index,int slot,int count){
        if(count<=1)return true;
        int lead=index%count;
        int bounce=index%(2*count-2);
        int edge=index%((count+1)/2);
        return motif switch{
            PulseMotif.Impact or PulseMotif.Breath=>true,
            PulseMotif.Wave=>slot==lead||slot==(lead+1)%count,
            PulseMotif.Sunrise=>slot<=lead,
            PulseMotif.Tide=>slot>=Math.Min(bounce,2*count-2-bounce),
            PulseMotif.Orbit=>slot==lead||slot==(lead+count/2)%count,
            PulseMotif.Duet=>slot/2==index%((count+1)/2),
            PulseMotif.Counter=>slot==lead||slot==(count-(index/2)%count)%count,
            PulseMotif.Steps=>slot==index/2%count||index%2==1&&slot==(index/2+1)%count,
            PulseMotif.Skip=>slot==(lead%((count+1)/2))*2+lead/((count+1)/2),
            PulseMotif.Blade=>slot==lead||index%2==1&&slot==(lead+count-1)%count,
            PulseMotif.Shards=>slot==lead||slot==(lead*3+1)%count,

            PulseMotif.Fan=>Math.Min(slot,count-1-slot)>=count/2-edge-(count%2==0?1:0),
            PulseMotif.Iris=>Math.Min(slot,count-1-slot)<=edge,
            PulseMotif.Wake=>slot==lead||slot==(lead+count-2)%count,
            PulseMotif.Triplet=>(slot+count-lead)%count<3,
            PulseMotif.Pendulum=>Math.Abs(slot-Math.Min(bounce,2*count-2-bounce))<=1,
            PulseMotif.Ripple=>slot==lead||index%3==2&&slot==(lead+count-1)%count,
            PulseMotif.Cross=>slot==lead||slot==(count-lead)%count,
            PulseMotif.Echo=>slot==lead||slot==(index/2)%count,
            PulseMotif.Bounce=>slot==Math.Min(bounce,2*count-2-bounce),
            PulseMotif.Mirror=>slot==lead||slot==count-1-lead,
            PulseMotif.Relay=>slot==(count-1-lead),
            PulseMotif.Split=>slot%2==index%2,
            PulseMotif.Tunnel=>Math.Min(slot,count-1-slot)==edge,
            PulseMotif.Comet=>slot==lead||slot==(lead+count-1)%count,
            PulseMotif.Zigzag=>slot==(lead%2==0?lead/2:count-1-lead/2),
            _=>slot==lead
        };
    }

    public static void Apply(IList<Fixture> fixtures,MusicSettings cfg,PulseStep step,double time){
        if(cfg.PulseOverride is PulseMotif manual&&Enum.IsDefined(manual))step=step with{Motif=manual};
        var pars=CinematicLayers.OrderPars(fixtures.Where(f=>!f.Moving&&f.Zone==ZonePattern.Auto&&
            f.Role!=FixtureRole.Disabled&&f.MusicGain>0),cfg.ParOrder);
        int companion=-1;
        if(step.Ensemble&&cfg.PulseOverride==null&&pars.Length>1){
            int first=-1;
            for(int i=0;i<pars.Length;i++)if(Lit(step.Motif,step.Index,i,pars.Length)){
                if(first>=0){first=-1;break;}
                first=i;
            }
            if(first>=0)companion=(first+pars.Length/2)%pars.Length;
        }
        double decay=Math.Clamp((time-step.Start)/Math.Max(.01,step.End-step.Start),0,1);
        for(int i=0;i<pars.Length;i++){
            var f=pars[i];
            bool lead=i==companion||Lit(step.Motif,step.Index,i,pars.Length);
            int cap=(int)Math.Round(Math.Clamp(cfg.Intensity,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
            double peak=.58+.42*step.Energy;
            double level=lead?cap*peak*(1-.45*decay):f.Intensity*.15;
            if(step.Motif==PulseMotif.Breath)
                level=cap*peak*(.58-.38*Math.Cos((step.Index+decay)*Math.PI/2));
            if(step.Motif==PulseMotif.Wave)
                level=cap*peak*(.55+.45*Math.Cos(2*Math.PI*(i-step.Index-decay)/pars.Length));
            if(step.Motif==PulseMotif.Echo&&lead&&i!=step.Index%pars.Length)level*=.54;
            if(step.Motif==PulseMotif.Wake&&lead&&i!=step.Index%pars.Length)level*=.38;
            if(step.Motif==PulseMotif.Pendulum&&lead){
                int bounce=step.Index%Math.Max(1,2*pars.Length-2);
                if(i!=Math.Min(bounce,2*pars.Length-2-bounce))level*=.48;
            }
            if(step.Ensemble&&lead&&step.Motif is not (PulseMotif.Wave or PulseMotif.Breath))
                level=Math.Max(level,cap*peak*.60);
            if(lead&&step.Flash&&decay<.52&&step.Motif is not (PulseMotif.Breath or PulseMotif.Wave)){
                level+=(cap-level)*cfg.PulseFlashMix/100.0;
                if(cfg.PulseFlashMix>0&&!cfg.CustomPalette&&cfg.AdaptiveStrobeColor)f.SetColor("#FFFFFF");
            }
            f.Intensity=Math.Clamp((int)Math.Round(level),0,cap);
            f.Mode="Manuale";
        }
    }
}

// One short window per detected musical impact, with a monotonic expiry.
// Reading a diagnostic or rendering a second window never advances the gate.
public sealed class DigitalAccent {
    double lastTrigger=double.NegativeInfinity;
    long lastBeat=-1;
    int accentIndex;
    public PulseStep? Current{get;private set;}
    public void Reset(){Current=null;accentIndex=0;lastBeat=-1;lastTrigger=double.NegativeInfinity;}
    public void Observe(DigitalMusicFrame frame,double now,MusicSettings? cfg=null){
        if(cfg?.DigitalShutter==false||frame.Quiet||frame.Energy<.045||now-frame.Seconds>.45){Current=null;return;}
        if(Current is PulseStep old&&now>=old.End)Current=null;
        double impactAt=frame.Impact?frame.Seconds:frame.LastImpactAt;
        double energy=frame.Impact?frame.Energy:frame.ImpactEnergy;
        if(impactAt<0||frame.Beats==lastBeat||energy<(cfg?.DigitalAccentThreshold??36)/100.0||now-impactAt>.16)return;
        lastBeat=frame.Beats;
        if(now-lastTrigger<(cfg?.DigitalAccentPauseMs??720)/1000.0)return;
        lastTrigger=now;
        Current=new(now,now+(energy>.74?.28:.16),PulseMotif.Solo,
            (int)(frame.Beats%int.MaxValue),energy,true,true){AccentIndex=accentIndex++};
    }
}
