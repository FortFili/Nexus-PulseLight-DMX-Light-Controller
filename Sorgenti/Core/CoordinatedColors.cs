namespace PulseLight.Core;

/// Apply only to automatic looks, before live overrides and after accent rendering.
/// The palette fades on musical boundaries. Fixture intensity and position are untouched.
public static class CoordinatedColors {
    static readonly (string A,string B)[] pairs=[
        ("#6545FC","#FF9248"),("#27B9F0","#FF5084"),("#CE45FD","#69D8FC"),
        ("#FE6042","#6D59FC"),("#38C694","#F454B7"),("#366DF6","#F5B254"),
        ("#AF4DF7","#FF689B"),("#F85FA6","#42C4E9")];
    public static void Apply(IList<Fixture> rig,MusicSettings cfg,ConcertCue cue,double beat){
        if(!cfg.PairedColors||cfg.CustomPalette||cfg.Theme!=ColorTheme.Adaptive||
            !string.IsNullOrEmpty(cfg.SceneFor(cue.Section))||!double.IsFinite(beat))return;
        double clock=Math.Max(0,beat)/(cue.Section is MusicSection.Build or MusicSection.Drop?4:8);
        int n=(int)(clock%pairs.Length);
        var current=pairs[n];
        var prior=pairs[(n+pairs.Length-1)%pairs.Length];
        double t=Math.Clamp((clock-Math.Floor(clock))*8,0,1);
        t=t*t*(3-2*t);
        string a=ShowTransition.BlendColor(prior.A,current.A,t);
        string b=ShowTransition.BlendColor(prior.B,current.B,t);
        int head=1;
        var pars=CinematicLayers.OrderPars(rig.Where(f=>!f.Moving&&f.Zone==ZonePattern.Auto&&
            f.Role!=FixtureRole.Disabled&&f.MusicGain>0),cfg.ParOrder);
        foreach(var f in rig){
            if(f.Zone!=ZonePattern.Auto||f.Role==FixtureRole.Disabled||f.MusicGain<=0)continue;
            int side=(f.Moving?head++:Array.IndexOf(pars,f))&1;
            int rgb=Convert.ToInt32(f.Color[1..],16);
            int r=rgb>>16,g=(rgb>>8)&255,blue=rgb&255;
            if(rgb==0||Math.Min(r,Math.Min(g,blue))>=238)continue;
            bool green=g>r*1.25&&g>blue*1.18;
            double weight=green?.86:cue.Section is MusicSection.Intro or MusicSection.Break?.08:.16;
            f.Color=ShowTransition.BlendColor(f.Color,side==0?a:b,weight);
        }
    }
}
