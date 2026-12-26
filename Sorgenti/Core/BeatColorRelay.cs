namespace PulseLight.Core;

// A continuous colour counterpoint. It cannot change the dimmer, shutter,
// motion, ring, or laser. No added on/off or white flash events.
public static class BeatColorRelay
{
    public static double Weight(double beat,int index,int count,bool reverse)
    {
        if(!double.IsFinite(beat)||beat<0||count<2||index<0||index>=count)return 0;
        // One travelling hue per beat, with a continuous handover.
        double slot=Math.Floor(beat),fraction=beat-slot;
        double t=fraction*fraction*(3-2*fraction);
        int a=(int)(slot%count),b=(a+1)%count;
        if(reverse){a=count-1-a;b=count-1-b;}
        return index==a?1-t:index==b?t:0;
    }
    public static string Describe(ConcertScore score,double position,MusicSettings cfg)
    {
        if(!cfg.BeatColorRelay||cfg.CustomPalette||cfg.Theme!=ColorTheme.Adaptive||cfg.Style is MusicStyle.Chill or MusicStyle.Cinematic)return "Look originale";
        var cue=score.CueAt(position);
        if(score.BeatConfidence<.08||!string.IsNullOrEmpty(cfg.SceneFor(cue.Section)))return "Look originale";
        if(ParRibbon.Selected(score,cue,cfg))return "PAR RIBBON / staffetta sovrapposta";
        return cue.Section switch{MusicSection.Drop=>"Staffetta cromatica / accenti",MusicSection.Build=>"Risposta cromatica",MusicSection.Groove=>"Contrappunto cromatico",_=>"Look originale"};
    }
    public static void Apply(ConcertScore score,IList<Fixture> fixtures,double position,MusicSettings cfg,EditorialCue? editorial)
    {
        if(Describe(score,position,cfg)=="Look originale"||editorial==null)return;
        var cue=score.CueAt(position);double beat=score.BeatPosition(position);
        if(beat<0||!double.IsFinite(beat))return;
        // The section entry belongs to the original score and its accents.
        if(cue.Section==MusicSection.Drop&&cue.Phrase==score.SectionSpan(cue.Phrase).First&&beat-score.BeatPosition(cue.Start)<1)return;
        bool ribbon=ParRibbon.Selected(score,cue,cfg);
        var candidates=fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.Zone==ZonePattern.Auto&&f.MusicGain>0);
        var pars=ribbon?ParRibbon.Order(candidates):CinematicLayers.OrderPars(candidates,cfg.ParOrder);
        if(pars.Length<2)return;
        bool reverse=cue.Phrase%2!=0;
        string color=editorial.Palette.B;
        if(!EffectFavorite.ValidColor(color)||color.Equals("#FFFFFF",StringComparison.OrdinalIgnoreCase)||color.Equals("#000000",StringComparison.OrdinalIgnoreCase))return;
        double amount=cue.Section==MusicSection.Drop?.30:cue.Section==MusicSection.Build?.22:.18;
        for(int i=0;i<pars.Length;i++){
            var f=pars[i];if(f.Intensity<=0)continue;
            double w=ribbon?ParRibbon.Weight(Math.Max(0,beat-score.BeatPosition(cue.Start)),i,pars.Length,reverse):Weight(beat,i,pars.Length,reverse);
            f.Color=ShowTransition.BlendColor(f.Color,color,w*amount);
        }
    }
}
