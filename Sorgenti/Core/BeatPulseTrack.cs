namespace PulseLight.Core;

public enum PulseTarget { AllLed, Par, Heads, Selection }
public readonly record struct BeatPulseCue(double Time, MusicSection Section, int Step);
public readonly record struct BeatPulseOptions(bool Enabled, int Strength, PulseTarget Target, int[]? Ids=null);
// Low-rate, low-contrast dimmer accents. Never writes shutter, laser or reset channels.
public sealed class BeatPulseTrack
{
    public const double Separation=1.2, Length=.8;
    public IReadOnlyList<BeatPulseCue> Cues { get; }
    BeatPulseTrack(BeatPulseCue[] cues) { Cues=Array.AsReadOnly(cues); }
    public static BeatPulseTrack Compose(ConcertScore score)
    {
        var result=new List<BeatPulseCue>();
        double last=-Separation;
        foreach(double beat in score.Beats){
            if(!double.IsFinite(beat)||beat<0||beat+Length>score.Duration||beat-last<Separation)continue;
            var cue=score.CueAt(beat);
            if(cue.Section!=MusicSection.Drop&&cue.Section!=MusicSection.Build)continue;
            if(beat+Length>cue.End)continue;
            result.Add(new(beat,cue.Section,result.Count));last=beat;
        }
        return new(result.ToArray());
    }
    public BeatPulseCue? At(double time){
        if(!double.IsFinite(time))return null;
        int lo=0,hi=Cues.Count-1,best=-1;
        while(lo<=hi){int m=(lo+hi)/2;if(Cues[m].Time<=time){best=m;lo=m+1;}else hi=m-1;}
        return best>=0&&time-Cues[best].Time<Length?Cues[best]:null;
    }
    public static double Envelope(double elapsed)=>!double.IsFinite(elapsed)||elapsed<=0||elapsed>=Length?0:Math.Pow(Math.Sin(Math.PI*elapsed/Length),2);
    public void Apply(IList<Fixture> fixtures,double time,int master,BeatPulseOptions options){
        if(!options.Enabled||master<=0||At(time) is not BeatPulseCue cue)return;
        var targets=fixtures.Where(f=>f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&(options.Target switch{
            PulseTarget.AllLed=>true,PulseTarget.Par=>!f.Moving,PulseTarget.Heads=>f.Moving,PulseTarget.Selection=>options.Ids?.Contains(f.Id)==true,_=>false})).OrderBy(f=>f.Id).ToArray();
        if(targets.Length==0)return;
        // One fixture per accent, with no change to position, color or ring.
        var f=targets[cue.Step%targets.Length];
        int limit=(int)Math.Floor(Math.Clamp(master,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
        double depth=Math.Clamp(options.Strength,0,100)/100.0*(cue.Section==MusicSection.Build?.12:.25);
        int delta=(int)Math.Floor(Math.Min(limit,Math.Max(0,f.Intensity))*depth*Envelope(time-cue.Time));
        if(delta>0)f.Intensity=Math.Max(0,f.Intensity-delta);
    }
}
