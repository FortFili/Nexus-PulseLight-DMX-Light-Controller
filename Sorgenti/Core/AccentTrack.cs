namespace PulseLight.Core;

public enum AccentKind { PreDrop, Impact, Phrase, Release }
public enum AccentColor { White, SceneColor, Contrast }
public enum AccentTarget { Spatial, AllPar, OddPar, EvenPar, Selection }
public readonly record struct AccentCue(double Time, AccentKind Kind, int Phrase, string ColorA, string ColorB);
public readonly record struct AccentOptions(bool Enabled, int Strength, bool PreDrop, bool Impact, bool Phrase, bool Release, AccentColor Color, AccentTarget Target, int[]? Ids=null);

// Discrete, preplanned LED accents. No shutter commands. Sparse events, smooth envelopes.
public sealed class AccentTrack
{
    public const double Separation = 4.0, Length = 1.20;
    public IReadOnlyList<AccentCue> Cues { get; }
    AccentTrack(AccentCue[] cues) { Cues = Array.AsReadOnly(cues); }
    public static AccentTrack Compose(ConcertScore score)
    {
        var candidates = new List<AccentCue>();
        for (int i=0;i<score.Cues.Count;i++) {
            var c=score.Cues[i]; var prev=i>0?score.Cues[i-1]:null;
            void Add(double time,AccentKind kind) {
                if(time>=0 && time+Length<=score.Duration) candidates.Add(new(time,kind,c.Phrase,c.ColorA,c.ColorB));
            }
            if(c.Section==MusicSection.Drop && prev?.Section!=MusicSection.Drop) {
                Add(c.Start,AccentKind.Impact);
                double pre=c.Start-4.5;
                if(pre>=0 && prev!=null && !score.Cues.Any(x=>x.Section==MusicSection.Drop && x.Start<c.Start && x.End>pre)) Add(pre,AccentKind.PreDrop);
            } else if(c.Section==MusicSection.Drop && c.End-c.Start>=2) Add(c.Start,AccentKind.Phrase);
            else if(c.Section==MusicSection.Break && prev?.Section==MusicSection.Drop) Add(c.Start,AccentKind.Release);
        }
        var selected=new List<AccentCue>();
        int Priority(AccentKind kind)=>kind switch {AccentKind.Impact=>0,AccentKind.PreDrop=>1,AccentKind.Release=>2,_=>3};
        foreach(var c in candidates.OrderBy(c=>Priority(c.Kind)).ThenBy(c=>c.Time))
            if(selected.All(x=>Math.Abs(x.Time-c.Time)>=Separation)) selected.Add(c);
        return new(selected.OrderBy(c=>c.Time).ToArray());
    }
    public AccentCue? At(double time) {
        if(!double.IsFinite(time))return null;
        int lo=0,hi=Cues.Count-1,best=-1;
        while(lo<=hi){int m=(lo+hi)/2;if(Cues[m].Time<=time){best=m;lo=m+1;}else hi=m-1;}
        return best>=0 && time-Cues[best].Time<Length ? Cues[best] : null;
    }
    static double Ease(double v){v=Math.Clamp(v,0,1);return v*v*(3-2*v);}
    public static double Envelope(double elapsed) => !double.IsFinite(elapsed)||elapsed<0||elapsed>=Length?0:elapsed<.32?Ease(elapsed/.32):1-Ease((elapsed-.32)/(Length-.32));
    static bool Allowed(AccentOptions options,AccentKind kind)=>kind switch{AccentKind.PreDrop=>options.PreDrop,AccentKind.Impact=>options.Impact,AccentKind.Phrase=>options.Phrase,_=>options.Release};
    static string Blend(string a,string b,double v){int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int C(int shift)=>(int)Math.Round(((x>>shift)&255)*(1-v)+((y>>shift)&255)*v);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    public void Apply(IList<Fixture> fixtures,double time,int master,AccentOptions options,ThemeCue? theme=null){
        if(!options.Enabled||master<=0||At(time) is not AccentCue cue||!Allowed(options,cue.Kind))return;
        var pars=fixtures.Where(f=>!f.Moving).OrderBy(f=>f.Id).ToArray();
        if(pars.Length==0)return;
        double strength=Math.Clamp(options.Strength,0,100)/100.0;
        foreach(var f in pars){
            if(f.Role==FixtureRole.Disabled||f.MusicGain<=0)continue;
            int slot=Array.IndexOf(pars,f),parity=RigGroups.Phase(f,true);
            bool target=options.Target switch{
                AccentTarget.AllPar=>true,AccentTarget.OddPar=>parity==0,AccentTarget.EvenPar=>parity==1,AccentTarget.Selection=>options.Ids?.Contains(f.Id)==true,
                _=>cue.Kind switch{AccentKind.PreDrop=>RigGroups.Phase(f,false)==0,AccentKind.Impact=>true,AccentKind.Phrase=>slot==cue.Phrase%pars.Length||parity==cue.Phrase%2,_=>RigGroups.Phase(f,false)==1}};
            if(!target)continue;
            double e=Envelope(time-cue.Time)*strength;if(e<=0)continue;
            // Max output follows master and per-fixture ceiling; accents cannot override disabled fixtures.
            int limit=(int)Math.Floor(Math.Clamp(master,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
            int level=Math.Min(limit,Math.Max(f.Intensity,(int)Math.Round(f.Intensity+(limit-f.Intensity)*e)));
            string color=options.Color switch{AccentColor.White=>"#FFFFFF",AccentColor.SceneColor=>parity==0?cue.ColorA:cue.ColorB,_=>parity==0?cue.ColorB:cue.ColorA};
            if(theme!=null&&theme.Theme!=ColorTheme.Legacy&&options.Color!=AccentColor.White)
                color=options.Color==AccentColor.Contrast?"#FFFFFF":ColorThemes.Paired(theme.Theme)&&(RigGroups.Phase(f)+(theme.WhiteFirst?1:0))%2==1?"#FFFFFF":ColorThemes.Hue(theme.Theme);
            f.SetColor(Blend(f.Color,color,e));f.Intensity=level;
        }
    }
}
