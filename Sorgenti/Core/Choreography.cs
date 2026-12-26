namespace PulseLight.Core;

// A deterministic beat-addressed editor, independent from DMX transport and existing score.
public enum ChoreoPattern { Wash, Breath, Chase, ReverseChase, Bounce, CenterOut, OutsideIn, Alternate, ColorExchange, Rise, Impact, Echo, Wave, Sparkle, Fan, Orbit, FigureEight, DoubleChase, Crossfire, Syncopation, Triplet, StrobeGrid }
public enum ChoreoScope { All, Pars, Heads, GroupA, GroupB, Custom, GroupC }
public sealed class ChoreoStep
{
    public ChoreoPattern Pattern {get;set;}=ChoreoPattern.Wave;
    public ChoreoScope Scope {get;set;}=ChoreoScope.All;
    public int[] Ids {get;set;}=[];
    public double Beats {get;set;}=4;
    public double Cycle {get;set;}=4;
    public int Level {get;set;}=75;
    public int Floor {get;set;}=25;
    public int Spread {get;set;}=85;
    public int Motion {get;set;}=50;
    public int Fade {get;set;}=30;
    public string ColorA {get;set;}="#7040FF";
    public string ColorB {get;set;}="#00D9FF";
    public bool Reverse {get;set;}
    public ChoreoColorMode ColorMode {get;set;}=ChoreoColorMode.ManualGradient;
    public AccentNotation Accent {get;set;}=AccentNotation.None;
    public bool Valid()=>Enum.IsDefined(ColorMode)&&Enum.IsDefined(Accent)&&Enum.IsDefined(Pattern)&&Enum.IsDefined(Scope)&&Ids!=null&&Ids.Length<=7&&Ids.Distinct().Count()==Ids.Length&&Ids.All(i=>i is >=1 and <=7)&&(Scope!=ChoreoScope.Custom||Ids.Length>0)&&double.IsFinite(Beats)&&Beats is >=.5 and <=64&&double.IsFinite(Cycle)&&Cycle is >=.5 and <=32&&Level is >=0 and <=100&&Floor is >=0 and <=100&&Spread is >=0 and <=100&&Motion is >=0 and <=100&&Fade is >=0 and <=100&&EffectFavorite.ValidColor(ColorA)&&EffectFavorite.ValidColor(ColorB);
    public ChoreoStep Copy()=>new(){Pattern=Pattern,Scope=Scope,Ids=Ids.ToArray(),Beats=Beats,Cycle=Cycle,Level=Level,Floor=Floor,Spread=Spread,Motion=Motion,Fade=Fade,ColorA=ColorA,ColorB=ColorB,Reverse=Reverse,ColorMode=ColorMode,Accent=Accent};
    public override string ToString()=>$"{Pattern} · {Beats:0.##} beat · {Scope}";
}
public sealed class ChoreoSequence
{
    public bool Loop {get;set;}=true;
    public List<ChoreoStep> Steps {get;set;}=[];
    public double Length=>Steps.Sum(s=>s.Beats);
    public bool Valid()=>Steps is {Count:>0 and <=32}&&Steps.All(s=>s!=null&&s.Valid())&&Length<=512;
    public (ChoreoStep Step,int Index,double Local) At(double beat){
        double t=Math.Max(0,double.IsFinite(beat)?beat:0);double len=Length;
        t=Loop?t%len:Math.Min(t,Math.Max(0,len-.000001));
        for(int i=0;i<Steps.Count;i++){if(t<Steps[i].Beats||i==Steps.Count-1)return(Steps[i],i,t);t-=Steps[i].Beats;}
        return(Steps[0],0,0);
    }
}
public sealed class ChoreoProfile
{
    public string Name {get;set;}="Festival / Chromatic";
    public int Master {get;set;}=75;
    public Dictionary<MusicSection,ChoreoSequence> Sections {get;set;}=new();
    public static readonly MusicSection[] Phases=[MusicSection.Intro,MusicSection.Groove,MusicSection.Build,MusicSection.Drop,MusicSection.Break];
    public bool Valid()=>!string.IsNullOrWhiteSpace(Name)&&Name.Length<=60&&Master is >=0 and <=100&&Sections!=null&&Sections.Count==Phases.Length&&Phases.All(p=>Sections.TryGetValue(p,out var s)&&s!=null&&s.Valid());
    public static ChoreoProfile Factory(int style=0){
        string a=style==1?"#FF5B18":style==2?"#004DFF":"#7040FF",b=style==1?"#FFD35A":style==2?"#00FFC8":"#00D9FF";
        ChoreoStep S(ChoreoPattern p,double n,double c,int floor=25,int level=85,bool rev=false)=>new(){Pattern=p,Beats=n,Cycle=c,Floor=floor,Level=level,ColorA=a,ColorB=b,Reverse=rev,ColorMode=ChoreoColorMode.Adaptive,Accent=p switch {ChoreoPattern.Impact=>AccentNotation.Impact,ChoreoPattern.Rise=>AccentNotation.Build,ChoreoPattern.StrobeGrid=>AccentNotation.Grid,ChoreoPattern.Echo=>AccentNotation.Answer,_=>AccentNotation.None}};
        ChoreoSequence Q(params ChoreoStep[] steps)=>new(){Steps=steps.ToList()};
        return new(){Name=style==1?"Ember / Amber":style==2?"Ocean / Neon":"Festival / Chromatic",Sections=new(){
            [MusicSection.Intro]=Q(S(ChoreoPattern.Breath,8,8,35,55),S(ChoreoPattern.Wash,8,8,50,65)),
            [MusicSection.Groove]=Q(S(ChoreoPattern.Alternate,8,4,35,75),S(ChoreoPattern.Wave,8,4,30,80)),
            [MusicSection.Build]=Q(S(ChoreoPattern.Rise,8,8,20,80),S(ChoreoPattern.CenterOut,4,4,30,90),S(ChoreoPattern.Echo,4,2,35,90)),
            [MusicSection.Drop]=Q(S(ChoreoPattern.Impact,2,2,35,95),S(ChoreoPattern.Chase,4,4,25,90),S(style==1?ChoreoPattern.Crossfire:style==2?ChoreoPattern.Wave:ChoreoPattern.Bounce,4,4,25,90),S(ChoreoPattern.ColorExchange,4,4,35,90),S(ChoreoPattern.OutsideIn,2,2,25,95),S(style==1?ChoreoPattern.Syncopation:style==2?ChoreoPattern.FigureEight:ChoreoPattern.Fan,4,4,30,90),S(ChoreoPattern.ReverseChase,4,4,25,90),S(style==1?ChoreoPattern.Alternate:ChoreoPattern.Orbit,4,4,30,90),S(ChoreoPattern.DoubleChase,4,4,30,95),S(ChoreoPattern.Crossfire,4,4,30,95),S(ChoreoPattern.Syncopation,4,4,30,95),S(ChoreoPattern.StrobeGrid,4,4,30,95)),
            [MusicSection.Break]=Q(S(ChoreoPattern.Wash,8,8,55,45),S(ChoreoPattern.Breath,8,8,45,50))}};
    }
}
public readonly record struct ChoreoLook(string Color,int Level,int Pan,int Tilt,bool Targeted);
public static class ChoreoEngine
{
    static double Unit(double x)=>Math.Clamp(x,0,1);
    static double Wave(double phase)=>.5+.5*Math.Cos(Math.Tau*phase);
    static double Ease(double x){x=Unit(x);return x*x*(3-2*x);}
    static string Mix(string a,string b,double t){int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int C(int s)=>(int)Math.Round(((x>>s)&255)*(1-t)+((y>>s)&255)*t);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    static bool Targets(ChoreoStep s,Fixture f,bool alternate)=>s.Scope switch{ChoreoScope.Pars=>!f.Moving,ChoreoScope.Heads=>f.Moving,ChoreoScope.GroupA=>RigGroups.Bank(f)==0,ChoreoScope.GroupB=>RigGroups.Bank(f)==1,ChoreoScope.GroupC=>RigGroups.Bank(f)==2,ChoreoScope.Custom=>s.Ids.Contains(f.Id),_=>true};
    static ChoreoLook Render(ChoreoStep s,Fixture f,double local,double x,int master,bool alternate,PaletteContext context,int stepIndex){
        double t=local/s.Cycle;double spread=s.Spread/100d;double sign=RigGroups.Phase(f,alternate)==0?1:-1;
        x=Unit(x);if(s.Reverse)x=1-x;
        double phase=x*spread,mid=Math.Abs(2*x-1),p=Wave(t-phase),mix=Wave(t*.5-phase),pan=0,tilt=0;
        double v=s.Pattern switch{
            ChoreoPattern.Wash=>1,ChoreoPattern.Breath=>Wave(t),ChoreoPattern.Chase=>Math.Pow(p,2),ChoreoPattern.ReverseChase=>Math.Pow(Wave(t+phase),2),
            ChoreoPattern.Bounce=>Math.Pow(1-Unit(Math.Abs(x-(1-Math.Abs(2*(t%1)-1)))*2),2),
            ChoreoPattern.CenterOut=>Wave(t-mid*spread),ChoreoPattern.OutsideIn=>Wave(t+mid*spread),ChoreoPattern.Alternate=>Wave(t+(sign<0?.5:0)),
            ChoreoPattern.ColorExchange=>.85+.15*p,ChoreoPattern.Rise=>Ease(local/s.Beats),ChoreoPattern.Impact=>Math.Exp(-3*local/s.Beats),
            ChoreoPattern.Echo=>.55*Wave(t)+.45*Wave(t-phase),ChoreoPattern.Wave=>p,ChoreoPattern.Sparkle=>.65*p+.35*Wave(t*.5+x*1.7),
            ChoreoPattern.DoubleChase=>Math.Pow(Wave(t*2-phase),2),ChoreoPattern.Crossfire=>Wave(t+(sign<0?.5:0)-mid*spread),ChoreoPattern.Syncopation=>.65*Wave(t-phase)+.35*Wave(t*3-phase),ChoreoPattern.Triplet=>Wave(t*3-phase),ChoreoPattern.StrobeGrid=>Wave(t*2-phase),
            ChoreoPattern.Fan=>.6+.4*p,ChoreoPattern.Orbit=>.65+.35*p,ChoreoPattern.FigureEight=>.6+.4*p,_=>p};
        if(s.Pattern==ChoreoPattern.ColorExchange)mix=Wave(t+(sign<0?.5:0));
        if(s.Pattern==ChoreoPattern.Impact)mix=1-Ease(local/s.Beats);
        switch(s.Pattern){case ChoreoPattern.Fan:pan=sign*(.25+.75*Wave(t));tilt=.3;break;case ChoreoPattern.Orbit:pan=sign*Math.Sin(Math.Tau*t);tilt=Math.Cos(Math.Tau*t);break;case ChoreoPattern.FigureEight:pan=sign*Math.Sin(Math.Tau*t);tilt=Math.Sin(2*Math.Tau*t);break;default:pan=sign*Math.Sin(Math.Tau*(t*.5-phase));tilt=.5*Math.Cos(Math.Tau*(t*.5-phase));break;}
        double level=master*s.Level/100d*(s.Floor/100d+(1-s.Floor/100d)*Unit(v))*Math.Clamp(f.MusicGain,0,100)/100d;
        var colors=ChoreoPalette.Resolve(s,context,stepIndex);
        string color=colors.Mode switch {ChoreoColorMode.Solid=>colors.A,ChoreoColorMode.Split=>sign>0?colors.A:colors.B,_=>Mix(colors.A,colors.B,Unit(mix))};
        return new(color,f.Role==FixtureRole.Disabled?0:(int)Math.Round(level), (int)Math.Round(Math.Clamp(f.ShowPanCenter+pan*16*s.Motion/100d*f.ShowMotionGain/100d,0,100)),(int)Math.Round(Math.Clamp(f.ShowTiltCenter+tilt*12*s.Motion/100d*f.ShowMotionGain/100d,0,100)),Targets(s,f,alternate));
    }
    public static ChoreoLook Sample(ChoreoSequence seq,Fixture f,double beat,double x,int master,bool alternate=false,PaletteContext context=default){
        var (step,index,local)=seq.At(beat);var next=Render(step,f,local,x,master,alternate,context,index);double fade=step.Fade/100d*Math.Min(1,step.Beats/2);
        if(fade>0&&local<fade&&(index>0||(seq.Loop&&beat>=seq.Length))){var prev=seq.Steps[(index+seq.Steps.Count-1)%seq.Steps.Count];var old=Render(prev,f,prev.Beats,x,master,alternate,context,(index+seq.Steps.Count-1)%seq.Steps.Count);if(old.Targeted&&next.Targeted){double w=Ease(local/fade);int L(int a,int b)=>(int)Math.Round(a+(b-a)*w);next=new(Mix(old.Color,next.Color,w),L(old.Level,next.Level),L(old.Pan,next.Pan),L(old.Tilt,next.Tilt),true);}}
        return next;
    }
    // The new live layer applies continuous RGB looks only. Rhythmic intensity and
    // movement are represented in the editor, not translated into new hardware commands.
    public static void ApplyPars(ChoreoProfile profile,IEnumerable<Fixture> fixtures,MusicSection section,double beat,int master,bool alternate,Dictionary<int,string> previous,double elapsed,PaletteContext context=default){
        if(!profile.Sections.TryGetValue(section,out var seq))return;
        var pars=fixtures.Where(f=>!f.Moving).OrderBy(f=>f.X).ThenBy(f=>f.Y).ThenBy(f=>f.Id).ToArray();
        int cap=Math.Clamp(master,0,100)*profile.Master/100;
        bool automatic=seq.At(beat).Step.ColorMode==ChoreoColorMode.Adaptive;
        for(int i=0;i<pars.Length;i++){
            var f=pars[i];var look=Sample(seq,f,beat,i/(double)Math.Max(1,pars.Length-1),cap,alternate,context);
            if(!look.Targeted||f.Role==FixtureRole.Disabled||f.MusicGain==0){previous.Remove(f.Id);continue;}
            string old=previous.TryGetValue(f.Id,out var prior)&&EffectFavorite.ValidColor(prior)?prior:f.Color;
            // Bounded RGB component change, independent of the pattern's preview rate.
            string target=look.Color;
            if(automatic&&context.DirectedLook is PaletteLook palette&&context.DirectedMotif is EditorialMotif motif){
                double x=i/(double)Math.Max(1,pars.Length-1),edge=Math.Abs(2*x-1);
                double weight=motif switch{
                    EditorialMotif.Wash or EditorialMotif.Breath or EditorialMotif.Ensemble or EditorialMotif.Resolve=>0,
                    EditorialMotif.CenterOut=>edge, EditorialMotif.OutsideIn=>1-edge,
                    EditorialMotif.Counterpoint=>i%2, EditorialMotif.Answer=>context.DirectedIndex%2==0?x:1-x,
                    EditorialMotif.NegativeSpace=>1-edge, EditorialMotif.Staircase=>Math.Round(x*3)/3,
                    EditorialMotif.Diagonal=>context.DirectedIndex%2==0?x:1-x, _=>x};
                target=Mix(palette.A,palette.B,Unit(weight));
            }
            int a=Convert.ToInt32(old[1..],16),b=Convert.ToInt32(target[1..],16);
            int max=(int)Math.Clamp(Math.Floor(Math.Clamp(elapsed,0,.1)*90),1,9);
            int C(int shift){int x=(a>>shift)&255,y=(b>>shift)&255;return x+Math.Clamp(y-x,-max,max);}
            string color=$"#{C(16):X2}{C(8):X2}{C(0):X2}";
            previous[f.Id]=color;f.SetColor(color);
            // Preserve the existing score dimmer; the new layer never raises it.
            f.Intensity=Math.Min(f.Intensity,cap*Math.Clamp(f.MusicGain,0,100)/100);
        }
    }
}
