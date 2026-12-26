namespace PulseLight.Core;

// Read-only artistic notation. No Fixture mutation, transport, or hardware output.
public enum EditorialMotif { Wash, Breath, Counterpoint, Diagonal, CenterOut, OutsideIn, Ribbon, Staircase, Answer, Ensemble, NegativeSpace, Resolve }
public enum HeadDrawing { Rest, Fan, Cross, Mirror, Orbit, Sweep, Diagonal, Diverge }
public enum AccentDrawing { None, Entry, Reply, Steps, Together, Counterpoint, Release }
public sealed record EditorialCue(int Index,int Phrase,double Start,double End,MusicSection Section,EditorialMotif Motif,HeadDrawing Heads,AccentDrawing Accent,PaletteLook Palette,double Energy,double Onset,string Reason);
public sealed class EditorialScore
{
    public IReadOnlyList<EditorialCue> Cues { get; }
    public double Duration { get; }
    EditorialScore(double duration,EditorialCue[] cues){Duration=duration;Cues=Array.AsReadOnly(cues);}
    sealed record Slice(int Phrase,double Start,double End,MusicSection Section,ConcertSample Audio,double Novelty,bool Entry,bool Exit,PaletteLook Palette);
    sealed record Path(double Cost,int Last,int Run,ulong Recent,Path? Previous);
    static readonly EditorialMotif[] Motifs=Enum.GetValues<EditorialMotif>();
    static uint Seed(string id){uint h=2166136261;foreach(char ch in id)h=unchecked((h^ch)*16777619u);return h;}
    public static EditorialScore Compose(ConcertScore score,string id,CancellationToken ct=default,OfflineMusicMap? map=null,MusicalIdentity? identity=null){
        var character=identity??MusicalIdentity.Analyze(score,map);
        var slices=new List<Slice>();uint seed=Seed(id);
        var grid=map is not null && map.Valid(score.Duration) && map.Beats.Length>=3 ? map.Beats : score.Beats.ToArray();
        var markers=map is not null && map.Valid(score.Duration) ? map.Boundaries.Concat(map.Downbeats).Distinct().OrderBy(x=>x).ToArray() : Array.Empty<double>();
        int Next(double t){int i=Array.BinarySearch(grid,t+1e-6);return i>=0?i+1:~i;}
        int NextMarker(double t){int i=Array.BinarySearch(markers,t+.12);return i>=0?i:~i;}
        
        ConcertSample Average(double start,double end){double e=0,b=0,m=0,h=0,o=0;int n=0;for(double t=start;t<end;t+=.08){var a=score.SampleAt(t);e+=a.Energy;b+=a.Bass;m+=a.Mid;h+=a.High;o=Math.Max(o,a.Onset);n++;}return n==0?score.SampleAt(start):new(e/n,b/n,m/n,h/n,o);}
        var old=Average(0,.15);var paletteHistory=new List<PaletteLook>();
        foreach(var cue in score.Cues){
            ct.ThrowIfCancellationRequested();
            bool entry=cue.Phrase==0||score.Cues[cue.Phrase-1].Section!=cue.Section;
            bool exit=cue.Phrase+1==score.Cues.Count||score.Cues[cue.Phrase+1].Section!=cue.Section;
            // Colours belong to a coherent phrase; visual punctuation is shorter.
            
            var phraseAudio=Average(cue.Start,cue.End);
            bool mono=(cue.Section is MusicSection.Intro or MusicSection.Break)||cue.Energy<.3||phraseAudio.Mid>phraseAudio.Bass+.15;
            var candidates=MusicalColorStory.Candidates(character,mono);
            double ColorCost(PaletteLook p){
                double cost=mono&&p.Mode!=ChoreoColorMode.Solid ? .55 : 0;
                if(!mono&&phraseAudio.Onset>.65&&p.Mode==ChoreoColorMode.Solid)cost+=.18;
                if(p.Name.Contains("Blu")||p.Name.Contains("turchese")||p.Name.Contains("Indaco"))cost+=.35;
                for(int k=0;k<paletteHistory.Count;k++){var previous=paletteHistory[paletteHistory.Count-1-k];if(p.A==previous.A)cost+=1.3/(k+1);if(p.B==previous.B)cost+=.6/(k+1);}
                return cost;
            }
            var palette=candidates.OrderBy(ColorCost).ThenBy(p=>Seed(id+"/"+cue.Phrase+"/"+p.Name)).First();
            if(mono)palette=new(palette.Name,palette.A,palette.A,ChoreoColorMode.Solid);
            paletteHistory.Add(palette);if(paletteHistory.Count>4)paletteHistory.RemoveAt(0);
            double t=cue.Start;
            while(t<cue.End-1e-8){
                int next=Next(t);
                int beats=score.BeatConfidence<.08?4:cue.Section switch{MusicSection.Drop=>1,MusicSection.Build=>2,MusicSection.Groove=>2,_=>4};
                int target=next+beats-1;
                double end=target<grid.Length?Math.Min(cue.End,grid[target]):cue.End;
                if(end<=t+.04)end=next+beats<grid.Length?Math.Min(cue.End,grid[next+beats]):cue.End;
                if(end<=t+1e-8)end=cue.End;
                int mark=NextMarker(t);if(mark<markers.Length&&markers[mark]<end-.12)end=markers[mark];
                var audio=Average(t,end);double novelty=.45*Math.Abs(audio.Energy-old.Energy)+.25*Math.Abs(audio.Bass-old.Bass)+.2*Math.Abs(audio.Mid-old.Mid)+.1*Math.Abs(audio.High-old.High);
                slices.Add(new(cue.Phrase,t,end,cue.Section,audio,novelty,entry&&t==cue.Start,exit&&end==cue.End,palette));old=audio;t=end;
            }
        }
        if(slices.Count==0)return new(score.Duration,[]);
        // Bounded beam search compares entire alternative sequences, not random presets.
        List<Path> beam=[new(0,-1,0,0,null)];
        var identityCosts=Motifs.Select(m=>MusicalColorStory.MotifCost(character.Character,m)*(.4+.6*character.Confidence)).ToArray();
        var localCosts=new double[Motifs.Length];
        for(int i=0;i<slices.Count;i++){
            ct.ThrowIfCancellationRequested();var s=slices[i];var future=slices[Math.Min(i+1,slices.Count-1)];var options=new List<Path>(beam.Count*Motifs.Length);
            // Local and identity costs are independent of path history. Keep arithmetic
            // and tie-break ordering identical, but evaluate them only once per motif.
            for(int m=0;m<Motifs.Length;m++)localCosts[m]=Local(s,future,Motifs[m],score.BeatConfidence)+identityCosts[m];
            foreach(var path in beam)for(int m=0;m<Motifs.Length;m++){
                var motif=Motifs[m];double cost=localCosts[m];
                int run=path.Last==m?path.Run+1:1;
                if(run>2&&(s.Section is MusicSection.Drop or MusicSection.Groove))cost+=2.8*(run-2);
                if(path.Last==m)cost+=(s.Section is MusicSection.Intro or MusicSection.Break)? .05 : .9;
                for(int k=0;k<4;k++)if(((path.Recent>>(k*4))&15)==(ulong)(m+1))cost+=.45/(k+1);
                if(path.Last>=0&&Quiet(Motifs[path.Last])!=Quiet(motif)&&s.Novelty<.08&&!s.Entry)cost+=.32;
                // Stable tie break; identical audio and track id produce identical scores.
                cost+=((seed+(uint)(i*31+m*73))%997)*.00001;
                options.Add(new(path.Cost+cost,m,run,((path.Recent<<4)|(uint)(m+1))&0xffff,path));
            }
            beam=options.OrderBy(x=>x.Cost).ThenBy(x=>x.Last).ThenBy(x=>x.Recent).DistinctBy(x=>(x.Last,x.Run,x.Recent)).Take(24).ToList();
        }
        var selected=new EditorialMotif[slices.Count];Path? best=beam[0];for(int i=selected.Length-1;i>=0;i--){selected[i]=Motifs[best!.Last];best=best.Previous;}
        var output=new EditorialCue[slices.Count];
        for(int i=0;i<output.Length;i++){
            var s=slices[i];var m=selected[i];
            var head=m switch{EditorialMotif.Wash or EditorialMotif.Breath=>HeadDrawing.Rest,EditorialMotif.CenterOut or EditorialMotif.Ensemble=>HeadDrawing.Fan,EditorialMotif.OutsideIn=>HeadDrawing.Cross,EditorialMotif.Counterpoint or EditorialMotif.Answer=>HeadDrawing.Mirror,EditorialMotif.Ribbon=>HeadDrawing.Orbit,EditorialMotif.Diagonal=>HeadDrawing.Diagonal,EditorialMotif.Staircase=>HeadDrawing.Sweep,EditorialMotif.NegativeSpace=>HeadDrawing.Diverge,_=>HeadDrawing.Rest};
            var accent=score.BeatConfidence<.08||s.Audio.Energy<.22?AccentDrawing.None:s.Entry&&s.Section==MusicSection.Drop?AccentDrawing.Entry:s.Exit?AccentDrawing.Release:m switch{EditorialMotif.Ensemble=>AccentDrawing.Together,EditorialMotif.Staircase or EditorialMotif.CenterOut=>AccentDrawing.Steps,EditorialMotif.Answer or EditorialMotif.Counterpoint=>AccentDrawing.Reply,EditorialMotif.Diagonal or EditorialMotif.Ribbon=>AccentDrawing.Counterpoint,_=>AccentDrawing.None};
            string reason=s.Entry?"Ingresso sezione":s.Exit?"Preparazione cambio":s.Novelty>.13?"Variazione spettrale":s.Audio.Onset>.55?"Attacco rilevato":"Contrasto e continuità";
            output[i]=new(i,s.Phrase,s.Start,s.End,s.Section,m,head,accent,s.Palette,s.Audio.Energy,s.Audio.Onset,reason);
        }
        return new(score.Duration,output);
    }
    static bool Quiet(EditorialMotif m)=>m is EditorialMotif.Wash or EditorialMotif.Breath or EditorialMotif.Resolve or EditorialMotif.NegativeSpace;
    static double Local(Slice s,Slice next,EditorialMotif m,double confidence){
        bool quiet=Quiet(m);if(confidence<.08)return m==EditorialMotif.Wash?0:quiet?1:6;
        double cost=0;var a=s.Audio;
        if(s.Section is MusicSection.Intro or MusicSection.Break)cost+=quiet?0:3;
        else if(s.Section==MusicSection.Drop)cost+=quiet?1.7:0;
        else if(s.Section==MusicSection.Build)cost+=m is EditorialMotif.Staircase or EditorialMotif.Ribbon or EditorialMotif.CenterOut?0:1.1;
        else cost+=m is EditorialMotif.Counterpoint or EditorialMotif.Answer or EditorialMotif.Diagonal?0:.65;
        if(a.Energy<.25)cost+=quiet?0:1.8;
        if(s.Entry&&s.Section==MusicSection.Drop)cost+=m==EditorialMotif.Ensemble?0:3.2;
        else if(m==EditorialMotif.Ensemble)cost+=1.15;
        if(s.Exit&&next.Section!=s.Section)cost+=m is EditorialMotif.Resolve or EditorialMotif.NegativeSpace?0:.7;
        if(a.Bass>a.High+.12)cost+=m is EditorialMotif.CenterOut or EditorialMotif.OutsideIn or EditorialMotif.Ensemble?0:.45;
        if(a.High>a.Bass+.12)cost+=m is EditorialMotif.Diagonal or EditorialMotif.Ribbon or EditorialMotif.Staircase?0:.45;
        if(a.Mid>a.Bass+.1)cost+=m is EditorialMotif.Counterpoint or EditorialMotif.Answer or EditorialMotif.Wash?0:.35;
        if(a.Onset>.5&&(m is EditorialMotif.Answer or EditorialMotif.Staircase or EditorialMotif.Ensemble))cost-=.38;
        if(s.Novelty>.13&&(m is EditorialMotif.Wash or EditorialMotif.Breath))cost+=.45;
        return cost;
    }
    public EditorialCue? At(double time){if(!double.IsFinite(time)||time<0||time>=Duration||Cues.Count==0)return null;int lo=0,hi=Cues.Count-1;while(lo<hi){int m=(lo+hi+1)/2;if(Cues[m].Start<=time)lo=m;else hi=m-1;}return Cues[lo];}
}
