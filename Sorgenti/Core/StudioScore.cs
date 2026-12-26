namespace PulseLight.Core;

// Stand-alone, editable artistic score. No transport, fixture state or physical commands.
public enum StudioPattern { Wash, Island, Fan, Mirror, Ribbon, Diagonal, CenterOut, OutsideIn, LeftAnswer, RightAnswer, Alternating, Frame, Staircase, ReverseStaircase, Ensemble, NegativeSpace, Asymmetric, Horizon }
public enum StudioPose { Rest, Fan, Cross, Parallel, Diagonal, Wide, Asymmetric, Vertical, Mirror, OrbitSketch }
public enum StudioAccent { None, Entry, Reply, Steps, Together, Counterpoint, Release, Phrase, Detail }
public enum StudioTheme { Automatic, Mono, Industrial, Ocean, Sunset, Neon, Cinematic, Forest, Ice, Custom }
public enum StudioGroup { All, Pars, Heads, Left, Right, Center, Custom }
public sealed record StudioCue(double Start,double End,MusicSection Section,StudioPattern Pattern,StudioPose Pose,StudioAccent Accent,StudioGroup Group,string Palette,string ColorA,string ColorB,double Energy,string Reason);
public sealed record StudioAssignment(int FixtureId,string Name,bool Moving,StudioGroup Group,bool Included);
public sealed record StudioDocument(int Schema,string Track,double Duration,double Bpm,double Confidence,StudioTheme Theme,StudioCue[] Cues,StudioAssignment[] Assignments);
public static class StudioComposer {
    public static StudioAssignment[] DefaultAssignments(IEnumerable<Fixture> fixtures)=>fixtures.OrderBy(f=>f.X).ThenBy(f=>f.Id).Select(f=>new StudioAssignment(f.Id,f.Name,f.Moving,f.X<.34?StudioGroup.Left:f.X>.66?StudioGroup.Right:StudioGroup.Center,true)).ToArray();
    public static StudioDocument Compose(TrackPlan plan,StudioTheme theme,StudioAssignment[] assignments,string a="#B49BE5",string b="#62B2C7",CancellationToken ct=default)=>StudioCompositionPlanner.Compose(plan,theme,assignments,a,b,ct);
    // Static composition weights for drawing a single selected cue; never time-dependent.
    public static double PreviewWeight(StudioPattern pattern,int index,int count){
        double x=index/(double)Math.Max(1,count-1),center=1-Math.Abs(2*x-1);
        return pattern switch{StudioPattern.Wash=>.7,StudioPattern.Island=>.22+.78*center,StudioPattern.Fan=>.4+.6*center,StudioPattern.Mirror=>.45+.55*Math.Abs(2*x-1),StudioPattern.Ribbon=>.5+.5*Math.Sin(x*Math.PI),StudioPattern.Diagonal=>.25+.75*x,StudioPattern.CenterOut=>.2+.8*center,StudioPattern.OutsideIn=>1-.8*center,StudioPattern.LeftAnswer=>x<.5?1:.25,StudioPattern.RightAnswer=>x>.5?1:.25,StudioPattern.Alternating=>index%2==0?1:.25,StudioPattern.Frame=>index==0||index==count-1?1:.25,StudioPattern.Staircase=>.2+.8*x,StudioPattern.ReverseStaircase=>1-.8*x,StudioPattern.Ensemble=>1,StudioPattern.NegativeSpace=>index%2==0?.25:1,StudioPattern.Asymmetric=>x<.35?.9:.45,_=>.6};
    }
    public static void Validate(StudioDocument d){
        if(d.Schema!=1||string.IsNullOrWhiteSpace(d.Track)||!double.IsFinite(d.Duration)||d.Duration<=0||d.Duration>1200.01||!double.IsFinite(d.Bpm)||!double.IsFinite(d.Confidence)||d.Cues==null||d.Cues.Length==0||d.Cues.Length>20000||d.Assignments==null||d.Assignments.Length>128||!Enum.IsDefined(d.Theme))throw new InvalidDataException("Partitura non valida");
        double previous=0;foreach(var c in d.Cues){if(c==null||!double.IsFinite(c.Start)||!double.IsFinite(c.End)||Math.Abs(c.Start-previous)>.002||c.End<=c.Start||c.End>d.Duration+.002||!Enum.IsDefined(c.Section)||!Enum.IsDefined(c.Pattern)||!Enum.IsDefined(c.Pose)||!Enum.IsDefined(c.Accent)||!Enum.IsDefined(c.Group)||!EffectFavorite.ValidColor(c.ColorA)||!EffectFavorite.ValidColor(c.ColorB)||!double.IsFinite(c.Energy)||c.Energy<0||c.Energy>1.001)throw new InvalidDataException("Cue non valida");previous=c.End;}
        if(Math.Abs(previous-d.Duration)>.002||d.Assignments.Any(x=>x==null||x.FixtureId<=0||!Enum.IsDefined(x.Group))||d.Assignments.Select(x=>x.FixtureId).Distinct().Count()!=d.Assignments.Length)throw new InvalidDataException("Copertura o assegnazioni non valide");
    }
    public static int IndexAt(StudioDocument d,double t){if(!double.IsFinite(t)||t<0||t>=d.Duration)return -1;int lo=0,hi=d.Cues.Length-1;while(lo<hi){int m=(lo+hi+1)/2;if(d.Cues[m].Start<=t)lo=m;else hi=m-1;}return lo;}
}
