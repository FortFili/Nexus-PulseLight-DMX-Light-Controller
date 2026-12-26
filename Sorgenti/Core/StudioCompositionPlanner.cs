namespace PulseLight.Core;

// Offline score authoring only. No physical commands, rendering loop or fixture mutations.
internal static class StudioCompositionPlanner {
    static readonly (string Name,string A,string B)[] Colors=[("Rosso", "#D94848","#D94848"),("Blu", "#345CC8","#345CC8"),("Ambra", "#DCA050","#DCA050"),("Bianco caldo", "#EEE3D2","#EEE3D2"),("Verde", "#419E73","#419E73"),("Indaco", "#6757B9","#6757B9"),("Rosa", "#C66E9E","#C66E9E"),("Ciano", "#319DA8","#319DA8"),("Rame / blu", "#C77745","#435D9B"),("Oceano", "#216B9B","#46A9AA"),("Tramonto", "#C94A54","#E1A35E"),("Neon", "#A951AE","#42A8C6"),("Cinema", "#B49470","#EEE3D2"),("Foresta", "#327F62","#A2B576"),("Ghiaccio", "#5C87C6","#BEDDE6"),("Vino / oro", "#8B435F","#DBB574"),("Viola / verde", "#7858B5","#5EA27F"),("Corallo / indaco", "#CA7164","#494D9E")];

    sealed record Slice(double Start,double End,ConcertCue Phrase,ConcertSample Sample,bool Entry,bool Quiet,bool Boundary);
    sealed record Node(double Cost,StudioPattern Pattern,Node? Parent);
    static uint Hash(string s){uint h=2166136261;foreach(char c in s)h=unchecked((h^c)*16777619u);return h;}
    static int Upper(double[] times,double value){int lo=0,hi=times.Length;while(lo<hi){int m=(lo+hi)/2;if(times[m]<=value)lo=m+1;else hi=m;}return lo;}
    static List<Slice> Segment(TrackPlan plan,CancellationToken ct){
        var score=plan.Score;var map=plan.AnalysisMap;bool valid=map!=null&&map.Valid(score.Duration);var beats=valid&&map!.Beats.Length>=3?map.Beats:score.Beats.ToArray();var boundaries=valid?map!.Boundaries:Array.Empty<double>();var result=new List<Slice>();
        foreach(var phrase in score.Cues){ct.ThrowIfCancellationRequested();bool quiet=phrase.Section is MusicSection.Intro or MusicSection.Break||phrase.Energy<.24||(!valid&&score.BeatConfidence<.08);double t=phrase.Start;
            while(t<phrase.End-1e-8){ct.ThrowIfCancellationRequested();int count=quiet?4:phrase.Section==MusicSection.Drop?1:2;int index=Upper(beats,t+.09)+count-1;double end=index<beats.Length?Math.Min(phrase.End,beats[index]):phrase.End;
                int next=Upper(boundaries,t+.25);bool boundary=next<boundaries.Length&&boundaries[next]<end-.1;if(boundary)end=boundaries[next];if(end<=t+.001)end=phrase.End;
                result.Add(new(t,end,phrase,score.SampleAt((t+end)*.5),Math.Abs(t-phrase.Start)<.001,quiet,boundary));t=end;}
        }return result;
    }
    static StudioPattern[] Options(Slice s)=>s.Quiet?[StudioPattern.Wash,StudioPattern.Island,StudioPattern.Frame,StudioPattern.Horizon,StudioPattern.NegativeSpace]:s.Phrase.Section switch{
        MusicSection.Drop=>[StudioPattern.Ensemble,StudioPattern.CenterOut,StudioPattern.OutsideIn,StudioPattern.Alternating,StudioPattern.LeftAnswer,StudioPattern.RightAnswer,StudioPattern.Mirror,StudioPattern.Diagonal,StudioPattern.NegativeSpace,StudioPattern.Staircase,StudioPattern.ReverseStaircase,StudioPattern.Asymmetric],
        MusicSection.Build=>[StudioPattern.Ribbon,StudioPattern.Fan,StudioPattern.Staircase,StudioPattern.CenterOut,StudioPattern.Frame,StudioPattern.Diagonal],
        _=>[StudioPattern.Ribbon,StudioPattern.LeftAnswer,StudioPattern.RightAnswer,StudioPattern.Alternating,StudioPattern.Island,StudioPattern.Diagonal,StudioPattern.Mirror,StudioPattern.Horizon]};
    static int Family(StudioPattern p)=>p switch{StudioPattern.Wash or StudioPattern.Horizon=>0,StudioPattern.Frame or StudioPattern.Mirror or StudioPattern.OutsideIn=>1,StudioPattern.Island or StudioPattern.CenterOut or StudioPattern.Fan=>2,StudioPattern.LeftAnswer or StudioPattern.RightAnswer or StudioPattern.Asymmetric=>3,StudioPattern.Staircase or StudioPattern.ReverseStaircase or StudioPattern.Diagonal or StudioPattern.Ribbon=>4,StudioPattern.Alternating or StudioPattern.NegativeSpace=>5,_=>6};
    static StudioPattern[] PlanPatterns(List<Slice> slices,uint seed,CancellationToken ct){
        var beam=new List<Node?>{null};
        for(int i=0;i<slices.Count;i++){ct.ThrowIfCancellationRequested();var s=slices[i];var candidates=new List<Node>();foreach(var old in beam)foreach(var p in Options(s)){
            double cost=old?.Cost??0;int depth=0;for(var q=old;q!=null&&depth<5;q=q.Parent,depth++)cost+=(q.Pattern==p?1.6:Family(q.Pattern)==Family(p) ? .35 : 0)/(depth+1);
            if(s.Entry&&s.Phrase.Section==MusicSection.Drop&&p==StudioPattern.Ensemble)cost-=1.4;
            if(s.Sample.Bass>s.Sample.High+.14&&p is StudioPattern.CenterOut or StudioPattern.OutsideIn)cost-=.35;
            if(s.Sample.High>s.Sample.Bass+.14&&p is StudioPattern.Diagonal or StudioPattern.Ribbon)cost-=.35;
            cost+=(Hash($"{seed}/{i}/{p}")%1000)*.0002;candidates.Add(new(cost,p,old));}
            // Distinct recent histories prevent near-identical alternatives taking the whole beam.
            beam=candidates.OrderBy(n=>n.Cost).GroupBy(n=>(n.Pattern,n.Parent?.Pattern,n.Parent?.Parent?.Pattern)).Select(g=>(Node?)g.First()).Take(24).ToList();
        }
        var result=new StudioPattern[slices.Count];var best=beam.FirstOrDefault();for(int i=result.Length-1;i>=0;i--){result[i]=best!.Pattern;best=best.Parent;}return result;
    }
    static int[] PalettePool(StudioTheme theme,bool quiet)=>theme switch{StudioTheme.Mono=>[0,1,2,3,4,5,6,7],StudioTheme.Industrial=>[0,2,8,15],StudioTheme.Ocean=>[1,7,9,14],StudioTheme.Sunset=>[0,2,10,17],StudioTheme.Neon=>[5,6,7,11,16],StudioTheme.Cinematic=>[2,3,12,15],StudioTheme.Forest=>[4,13,16],StudioTheme.Ice=>[1,3,7,14],_=>quiet?[0,1,2,3,4,5,6,7,12,13,14]:Enumerable.Range(0,Colors.Length).ToArray()};
    static (string Name,string A,string B)[] PlanColors(List<Slice> slices,StudioTheme theme,string a,string b,uint seed){
        var recent=new Queue<int>();var result=new (string,string,string)[slices.Count];int pick=-1;var prior=MusicSection.Listening;
        for(int i=0;i<slices.Count;i++){var s=slices[i];if(pick<0||s.Phrase.Section!=prior||s.Entry){var pool=PalettePool(theme,s.Quiet);pick=pool.OrderBy(x=>recent.Contains(x)?2:0).ThenBy(x=>Hash($"{seed}/palette/{s.Phrase.Phrase}/{x}")).First();recent.Enqueue(pick);if(recent.Count>3)recent.Dequeue();prior=s.Phrase.Section;}
            var c=theme==StudioTheme.Custom?("Personalizzata",a,b):Colors[pick];if(s.Quiet&&theme==StudioTheme.Automatic)c=(c.Item1,c.Item2,c.Item2);result[i]=c;
        }return result;
    }
    static StudioPose SelectPose(Slice s,StudioPattern p,Queue<StudioPose> history,uint seed,int i){
        StudioPose[] choices=s.Quiet?[StudioPose.Rest,StudioPose.Vertical,StudioPose.Parallel]:[StudioPose.Fan,StudioPose.Cross,StudioPose.Parallel,StudioPose.Diagonal,StudioPose.Wide,StudioPose.Asymmetric,StudioPose.Mirror,StudioPose.OrbitSketch];
        var preferred=Family(p) switch{1=>StudioPose.Mirror,2=>StudioPose.Fan,3=>StudioPose.Asymmetric,4=>StudioPose.Diagonal,_=>StudioPose.Parallel};
        var value=choices.OrderBy(x=>(history.Contains(x)?2:0)+(x==preferred?0:1)).ThenBy(x=>Hash($"{seed}/pose/{i}/{x}")).First();history.Enqueue(value);if(history.Count>3)history.Dequeue();return value;
    }
    static StudioGroup Target(StudioPattern p)=>p switch{StudioPattern.LeftAnswer=>StudioGroup.Left,StudioPattern.RightAnswer=>StudioGroup.Right,StudioPattern.Island=>StudioGroup.Center,_=>StudioGroup.All};
    public static StudioDocument Compose(TrackPlan plan,StudioTheme theme,StudioAssignment[] assignments,string a,string b,CancellationToken ct){
        var slices=Segment(plan,ct);uint seed=Hash(plan.TrackId);var patterns=PlanPatterns(slices,seed,ct);var colors=PlanColors(slices,theme,a,b,seed);var poses=new Queue<StudioPose>();var cues=new StudioCue[slices.Count];
        for(int i=0;i<slices.Count;i++){ct.ThrowIfCancellationRequested();var s=slices[i];var p=patterns[i];var c=colors[i];var pose=SelectPose(s,p,poses,seed,i);var accent=s.Quiet?StudioAccent.None:s.Entry?StudioAccent.Phrase:s.Boundary?StudioAccent.Detail:StudioAccent.None;var reason=s.Entry?"Ingresso frase":s.Boundary?"Confine musicale":"Continuità / contrasto";cues[i]=new(s.Start,s.End,s.Phrase.Section,p,pose,accent,Target(p),c.Name,c.A,c.B,s.Sample.Energy,reason);}
        var doc=new StudioDocument(1,plan.TrackId,plan.Score.Duration,plan.Score.Bpm,plan.Score.BeatConfidence,theme,cues,assignments.ToArray());StudioComposer.Validate(doc);return doc;
    }
}
