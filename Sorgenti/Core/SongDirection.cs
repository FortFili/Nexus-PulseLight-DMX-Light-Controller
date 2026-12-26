namespace PulseLight.Core;

public enum SongDirection { Auto, Original, Ensemble, Contrast }

public static class SongLighting {
    // Use the look and palette composed for this particular song, including manual edits.
    public static PulseMotif Arrange(ConcertCue cue,MusicalCharacter character,int bar,int drop,double strength){
        int offset=(int)cue.Look+cue.Phrase+(int)character;
        var motif=PulseArrangement.Choose(character,cue.Section,bar+offset,drop,strength);
        if(bar%3!=0)return motif;
        return cue.Look switch{
            ConcertLook.CrossWash or ConcertLook.SplitColors=>PulseMotif.Split,
            ConcertLook.Drift or ConcertLook.TravelingWave=>PulseMotif.Wave,
            ConcertLook.RisingFan or ConcertLook.DropFanOut=>PulseMotif.Fan,
            ConcertLook.Tension=>PulseMotif.Iris,
            ConcertLook.DropExchange or ConcertLook.DropAnswer=>PulseMotif.Duet,
            ConcertLook.DropOrbit=>PulseMotif.Orbit,
            ConcertLook.DropCascade=>PulseMotif.Triplet,
            ConcertLook.DropSplit=>PulseMotif.Cross,
            _=>motif
        };
    }

    public static bool KeepOriginal(ConcertCue cue,int bar,SongDirection direction){
        if(direction==SongDirection.Original)return true;
        if(direction!=SongDirection.Auto)return false;
        if(cue.Section is MusicSection.Intro or MusicSection.Break)return true;
        if(cue.Section==MusicSection.Drop||cue.Section==MusicSection.Build)return false;
        return (cue.Phrase+bar+(int)cue.Look)%3==0;
    }

    // Only the dimmer layer is mixed. Explicit overrides retain their original choreography.
    public static PulseMotif? Render(IList<Fixture> rig,MusicSettings cfg,ConcertCue cue,
        PulseStep step,double pos,double beat,double startBeat,SongDirection direction){
        if(!cfg.PulseChases||!string.IsNullOrEmpty(cfg.SceneFor(cue.Section)))return null;
        if(cfg.PulseOverride is PulseMotif chosen){
            PulseSequence.Apply(rig,cfg,step,pos);return chosen;
        }
        int bar=(int)Math.Max(0,Math.Floor((beat-startBeat)/4));
        if(KeepOriginal(cue,bar,direction))return null;
        bool drop=cue.Section==MusicSection.Drop;
        bool solo=direction!=SongDirection.Ensemble&&cfg.EffectBalance!=EffectBalance.Ensemble&&
            !drop&&cue.Section==MusicSection.Groove&&step.Flash&&
            (int)Math.Max(0,Math.Floor(beat))%16==7;
        var motif=solo?PulseMotif.Solo:GroupMotif(step.Motif);
        double mix=direction==SongDirection.Contrast?.79:drop?.68:cue.Section==MusicSection.Build?.58:.40;
        if(solo)mix=.78;
        var before=rig.Select(f=>f.Intensity).ToArray();
        PulseSequence.Apply(rig,cfg,step with{Motif=motif,Ensemble=!solo},pos);
        for(int i=0;i<rig.Count;i++){
            var f=rig[i];
            if(f.Moving||f.Role==FixtureRole.Disabled||f.Zone!=ZonePattern.Auto||f.MusicGain<=0)continue;
            double weight=step.Flash&&f.Intensity>before[i]?Math.Max(.72,mix):mix;
            f.Intensity=Math.Clamp((int)Math.Round(before[i]*(1-weight)+f.Intensity*weight),0,
                (int)Math.Round(cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0));
        }
        CoordinatedColors.Apply(rig,cfg,cue,beat);
        return motif;
    }
    public static PulseMotif GroupMotif(PulseMotif motif)=>motif switch{
        PulseMotif.Solo=>PulseMotif.Triplet,PulseMotif.Relay=>PulseMotif.Comet,
        PulseMotif.Zigzag=>PulseMotif.Cross,PulseMotif.Skip=>PulseMotif.Split,
        PulseMotif.Bounce=>PulseMotif.Pendulum,PulseMotif.Steps=>PulseMotif.Fan,
        _=>motif
    };
}
