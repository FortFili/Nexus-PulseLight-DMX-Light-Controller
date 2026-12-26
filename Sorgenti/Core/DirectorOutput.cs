namespace PulseLight.Core;

public static class PulseParRouting {
    public static Dictionary<int,StrobeValue> Expand(IEnumerable<Fixture> fixtures,MusicSettings cfg,
        Dictionary<int,StrobeValue> commands,bool drop){
        if(commands.Count==0||cfg.StrobeTarget is StrobeTarget.Heads or StrobeTarget.Selection or StrobeTarget.Group)
            return commands;
        var pars=CinematicLayers.OrderPars(fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0),cfg.ParOrder);
        int lead=Array.FindIndex(pars,f=>commands.ContainsKey(f.Id));
        if(lead<0)return commands;
        var pattern=commands[pars[lead].Id];
        bool all=drop?cfg.AllParsOnDrop:cfg.AllParsOnBeat;
        int needed=(all?pars.Length:2)-pars.Count(f=>commands.ContainsKey(f.Id));
        for(int i=1;i<pars.Length&&needed>0;i++){
            var f=pars[(lead+i)%pars.Length];
            if(commands.ContainsKey(f.Id))continue;
            int cap=(int)Math.Round(Math.Min(cfg.StrobeLevel,cfg.Intensity)*Math.Clamp(f.MusicGain,0,100)/100.0);
            if(cap<=0)continue;
            commands[f.Id]=new(Math.Min(pattern.Level,cap),pattern.Speed,pattern.White);
            needed--;
        }
        return commands;
    }
}

// One filter per desk. Keep live overrides out of the filter history.
public sealed class DigitalBlend {
    readonly Dictionary<int,(double Level,double R,double G,double B)> history=new();
    double last=-1;
    public void Reset(){history.Clear();last=-1;}
    public void Render(IList<Fixture> rig,DigitalMusicFrame frame,MusicSettings cfg,PulseStep step,double now,bool chase){
        if(frame.Quiet||frame.Energy<.045){
            Reset();foreach(var f in rig){f.Intensity=0;f.White=f.Ring=0;}return;
        }
        double dt=last<0?.04:Math.Clamp(now-last,0,.4);
        if(last>=0&&now-last>.45)Reset();
        last=now;
        double alpha=cfg.DigitalBlendMs==0?1:1-Math.Exp(-dt*1000/cfg.DigitalBlendMs);
        double mix=chase?cfg.DigitalChaseMix/100.0:0;
        var baseValues=rig.Select(f=>(f.Intensity,f.Color)).ToArray();
        if(mix>0)PulseSequence.Apply(rig,cfg,step with{Flash=step.Flash&&cfg.DigitalWhiteHits},now);
        for(int i=0;i<rig.Count;i++){
            var f=rig[i];
            if(f.Role==FixtureRole.Disabled||f.MusicGain<=0){history.Remove(f.Id);f.Intensity=0;continue;}
            int rgb=Convert.ToInt32(f.Color[1..],16),original=Convert.ToInt32(baseValues[i].Color[1..],16);
            double Target(int shift)=>((rgb>>shift)&255)*mix+((original>>shift)&255)*(1-mix);
            double level=baseValues[i].Intensity*(1-mix)+f.Intensity*mix;
            if(!history.TryGetValue(f.Id,out var prior))prior=(0,Target(16),Target(8),Target(0));
            double Fade(double a,double b)=>a+(b-a)*alpha;
            double intensityAlpha=chase&&cfg.DigitalBlendMs>0?
                1-Math.Exp(-dt*1000/(cfg.DigitalBlendMs*(level>prior.Level?.42:.72))):alpha;
            double v=prior.Level+(level-prior.Level)*intensityAlpha,r=Fade(prior.R,Target(16)),g=Fade(prior.G,Target(8)),b=Fade(prior.B,Target(0));
            history[f.Id]=(v,r,g,b);
            int cap=(int)Math.Round(cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0);
            f.Intensity=Math.Clamp((int)Math.Round(v),0,cap);
            f.Color=$"#{(int)Math.Round(r):X2}{(int)Math.Round(g):X2}{(int)Math.Round(b):X2}";
        }
    }
}

public sealed class DigitalEspGate {
    double lastC=-1,lastM=-1;
    byte c,m;
    byte queuedKitchen;
    bool queuedMobile;
    double queuedAt=-1;
    public void Reset(){lastC=lastM=queuedAt=-1;c=m=queuedKitchen=0;queuedMobile=false;}
    public (byte,byte) Apply((byte Kitchen,byte Mobile) cue,DigitalMusicFrame frame,int msC,int msM){
        double now=frame.Seconds;
        if(frame.Quiet||frame.Energy<.045){Reset();return (0,0);}
        if(now<lastC||now<lastM)Reset();
        if(frame.Impact||frame.Kick>.6||frame.Snare>.6){
            queuedKitchen=(byte)(cue.Kitchen&63);queuedMobile=(cue.Mobile&1)!=0;queuedAt=now;
        }
        bool recent=queuedAt>=0&&now>=queuedAt&&now-queuedAt<.16;
        if(lastC<0||now-lastC>=msC*.001){
            byte next=recent&&queuedKitchen!=0?queuedKitchen:(byte)(cue.Kitchen&63);
            if(c!=next){c=next;lastC=now;}
            queuedKitchen=0;
        }
        if(lastM<0||now-lastM>=msM*.001){
            byte next=recent&&queuedMobile?(byte)1:(byte)(cue.Mobile&1);
            if(m!=next){m=next;lastM=now;}
            queuedMobile=false;
        }
        return (c,m);
    }
}
