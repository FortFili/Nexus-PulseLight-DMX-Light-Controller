namespace PulseLight.Core;

/// Apply the same target, level and head calibration rules to the stage and the cue report.
public static class StrobeRouting {
    public static int[] ManualIds(IEnumerable<Fixture> rig,StrobeTarget target,bool heads,int[] selection)=>
        rig.Where(f=>f.Role!=FixtureRole.Disabled&&(!f.Moving||heads)&&
            (target switch {
                StrobeTarget.Par=>!f.Moving,
                StrobeTarget.Heads=>f.Moving,
                StrobeTarget.Group or StrobeTarget.Selection=>selection.Contains(f.Id),
                _=>true
            })).Select(f=>f.Id).ToArray();

    public static Dictionary<int,StrobeValue> Calibrate(IEnumerable<Fixture> rig,MusicSettings cfg,
        Dictionary<int,StrobeValue> commands){
        if(commands.Count==0)return commands;
        foreach(var f in rig){
            if(!commands.TryGetValue(f.Id,out var v))continue;
            if(f.Role==FixtureRole.Disabled||f.Moving&&!cfg.StrobeHeadsConfirmed)commands.Remove(f.Id);
            else if(f.Moving&&cfg.StrobeHeadSpeed>0)commands[f.Id]=v with{Speed=Math.Clamp(cfg.StrobeHeadSpeed,1,255)};
        }
        return commands;
    }

    public static Dictionary<int,StrobeValue> Route(IList<Fixture> rig,MusicSettings cfg,
        Dictionary<int,StrobeValue> raw,bool drop,bool headAccent){
        if(raw.Count==0)return raw;
        if(cfg.StrobeTarget is StrobeTarget.Spatial or StrobeTarget.Hybrid){
            var v=raw.Values.MaxBy(x=>x.Level);
            bool needPar=!rig.Any(f=>!f.Moving&&raw.ContainsKey(f.Id));
            foreach(var f in rig){
                if(f.Role==FixtureRole.Disabled||f.MusicGain<=0||raw.ContainsKey(f.Id))continue;
                if(f.Moving?(!headAccent||!cfg.StrobeHeadsConfirmed):!needPar)continue;
                int cap=(int)Math.Round(Math.Min(cfg.StrobeLevel,cfg.Intensity)*Math.Clamp(f.MusicGain,0,100)/100.0);
                if(cap<=0)continue;
                raw[f.Id]=v with{Level=Math.Min(v.Level,cap)};
                if(!f.Moving)needPar=false;
            }
        }
        PulseParRouting.Expand(rig,cfg,raw,drop);
        return Calibrate(rig,cfg,raw);
    }

    public static Dictionary<int,StrobeValue> Live(IList<Fixture> rig,MusicSettings cfg,StrobeOptions options,
        PulseStep accent,double now){
        if(!cfg.DigitalShutter)return new();
        if(options.Target is StrobeTarget.Spatial or StrobeTarget.Hybrid&&
            options.HeadsConfirmed&&accent.Energy>=.78&&
            !rig.Any(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0))
            options=options with{Target=StrobeTarget.Heads};
        var raw=PulseSequence.AccentCommands(rig,cfg,options,accent,now);
        return Route(rig,cfg,raw,false,accent.Energy>=.78&&options.HeadsConfirmed);
    }

    public static Dictionary<int,StrobeValue> Prepared(IList<Fixture> rig,MusicSettings cfg,StrobeOptions options,
        ConcertPlayback performance,ConcertScore score,double pos){
        if(!options.Enabled||PreparedAudioSilence.IsQuiet(score,pos))return new();
        var track=performance.StrobesFor(cfg.StrobeExtendedDrops,cfg.StrobeDropBursts,cfg.StrobeTarget);
        var cue=track.At(pos);
        bool drop=score.CueAt(pos).Section==MusicSection.Drop||cue?.Kind==StrobeKind.Impact;
        bool heads=options.HeadsConfirmed&&(cue?.Kind is StrobeKind.Impact or StrobeKind.DropBurst ||
            drop&&(cue==null||cue?.Kind==StrobeKind.DropSequence));
        var raw=Raw(rig,cfg,options,performance,score,pos);
        return Route(rig,cfg,raw,drop,heads);
    }

    static Dictionary<int,StrobeValue> Raw(IList<Fixture> rig,MusicSettings cfg,StrobeOptions options,
        ConcertPlayback performance,ConcertScore score,double pos){
        var track=performance.StrobesFor(cfg.StrobeExtendedDrops,cfg.StrobeDropBursts,cfg.StrobeTarget);
        var cue=track.At(pos);
        if(cue==null&&performance.Sequence.At(pos) is PulseStep beat&&beat.Burst&&
            track.FreeBetween(beat.Start-StrobeTrack.BurstRestSeconds,beat.Start+.18+StrobeTrack.BurstRestSeconds))
            return PulseSequence.AccentCommands(rig,cfg,options,
                beat with{End=Math.Min(beat.End,beat.Start+.18)},pos);
        if(cue is not StrobeCue c)return new();
        if(!(c.Kind switch{StrobeKind.Suspense=>cfg.StrobeSuspense,StrobeKind.Impact=>cfg.StrobeImpact,StrobeKind.DropBurst=>cfg.StrobeDropBursts,StrobeKind.DropSequence=>cfg.StrobeExtendedDrops&&cfg.StrobePhrase,_=>cfg.StrobePhrase}))return new();
        var opts=options;double energy=Math.Clamp(score.SampleAt(pos).Energy,0,1);
        bool dropShutter=c.Kind==StrobeKind.Impact||c.Kind==StrobeKind.DropBurst||c.Kind==StrobeKind.DropSequence;
        bool buildRamp=c.Kind==StrobeKind.Suspense&&cfg.StrobeBuildRamp;
        int dim=(int)Math.Round(opts.Level*(dropShutter?.65+.35*energy:buildRamp?.55+.35*energy:.35+.40*energy));
        // 2.2.4: CH5 piu veloce nei drop e nella rampa verso il drop (mai piu lento del valore calibrato).
        int shutter=dropShutter?Math.Max(opts.Speed,cfg.StrobeDropSpeed):buildRamp?Math.Max(opts.Speed,(int)Math.Round(opts.Speed+(cfg.StrobeDropSpeed-opts.Speed)*.6)):opts.Speed;
        opts=opts with{Speed=Math.Clamp(shutter,1,255)};
        opts=opts with{Level=dim,Color=cfg.AdaptiveStrobeColor&&(c.Kind==StrobeKind.Impact||c.Kind==StrobeKind.Phrase||c.Kind==StrobeKind.DropBurst||c.Phrase%3==0)?StrobeColor.White:opts.Color};
        if(opts.Target==StrobeTarget.Spatial&&c.Kind==StrobeKind.Impact){
            // A confirmed but disabled or absent head bank cannot consume the impact.
            var group=StrobeTrack.Commands(rig,opts,cfg.Intensity,c);
            if(group.Count==0)return StrobeTrack.Commands(rig,opts with{Target=StrobeTarget.Par},cfg.Intensity,c);
        }
        if(opts.Target==StrobeTarget.Hybrid)return cfg.ArtisticHybrid?track.ArtisticHybridCommands(rig,opts,cfg.Intensity,c,score):track.HybridCommands(rig,opts,cfg.Intensity,c);
        if(c.Kind==StrobeKind.DropSequence)return track.DropSequenceCommands(rig,opts,cfg.Intensity,c);
        if(c.Kind==StrobeKind.DropBurst)return track.BurstCommands(rig,opts,cfg.Intensity,c,energy);
        if(cfg.StageHarmony&&opts.Target==StrobeTarget.Spatial)
            return track.PhysicalGroupCommands(rig,opts,cfg.Intensity,c);
        if(cfg.CinematicLayers&&opts.Target==StrobeTarget.Spatial&&c.Kind==StrobeKind.Phrase)
            return track.SpatialPhraseCommands(rig,opts,cfg.Intensity,c);
        return StrobeTrack.Commands(rig,opts,cfg.Intensity,cue);
    }
}
