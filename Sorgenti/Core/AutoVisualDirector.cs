namespace PulseLight.Core;

// A read-only storyboard. No shutter, dimmer, transport or fixture writes.
public enum VisualMotif { Ensemble, Staircase, Mirror, CenterOut, SideAnswer, Wash, Ribbon, Hold }
public sealed record VisualPhrase(int Phrase,double Start,double End,MusicSection Section,VisualMotif Motif,PaletteLook Palette,double Energy,double Bass,double Mid,double High,double Novelty,string Reason);
public sealed class AutoVisualDirector
{
    public IReadOnlyList<VisualPhrase> Phrases { get; }
    AutoVisualDirector(VisualPhrase[] phrases)=>Phrases=Array.AsReadOnly(phrases);
    public static AutoVisualDirector Compose(ConcertScore score,string trackId)
    {
        var result=new List<VisualPhrase>();
        var step=new ChoreoStep{ColorMode=ChoreoColorMode.Adaptive,Pattern=ChoreoPattern.Wave};
        ConcertSample Average(double start,double end){
            double e=0,b=0,m=0,h=0,o=0;int n=0;
            for(double t=start;t<end;t+=.25){var s=score.SampleAt(t);e+=s.Energy;b+=s.Bass;m+=s.Mid;h+=s.High;o+=s.Onset;n++;}
            if(n==0)return score.SampleAt(start);
            return new(e/n,b/n,m/n,h/n,o/n);
        }
        foreach(var cue in score.Cues){
            var now=Average(cue.Start,cue.End);var before=Average(Math.Max(0,cue.Start-2),cue.Start);
            double novelty=Math.Clamp(.4*Math.Abs(now.Energy-before.Energy)+.3*Math.Abs(now.Bass-before.Bass)+.15*Math.Abs(now.Mid-before.Mid)+.15*Math.Abs(now.High-before.High),0,1);
            var last=result.LastOrDefault();bool entry=last==null||last.Section!=cue.Section;
            VisualMotif motif=cue.Section switch {
                MusicSection.Intro=>VisualMotif.Wash,
                MusicSection.Break=>VisualMotif.Hold,
                MusicSection.Build=>now.High>now.Bass?VisualMotif.Ribbon:VisualMotif.Staircase,
                MusicSection.Drop when entry=>VisualMotif.Ensemble,
                MusicSection.Drop=>now.Bass>now.High?VisualMotif.CenterOut:VisualMotif.SideAnswer,
                _=>now.Mid>now.Bass?VisualMotif.Mirror:VisualMotif.Ribbon};
            if(!entry&&last?.Motif==motif&&(cue.Section is MusicSection.Drop or MusicSection.Groove))motif=motif==VisualMotif.Mirror?VisualMotif.Ribbon:VisualMotif.Mirror;
            // Low-confidence rhythm still has a useful static colour story, but no beat claim.
            if(score.BeatConfidence<.08)motif=VisualMotif.Wash;
            var context=new PaletteContext(cue.Section,now.Energy,cue.Phrase,trackId);
            var palette=ChoreoPalette.Resolve(step,context,0);
            if(now.Energy<.3||cue.Section is MusicSection.Intro or MusicSection.Break||now.Mid>now.Bass+.15){
                palette=new(palette.Name+" / uniforme",palette.A,palette.A,ChoreoColorMode.Solid);
            }
            // Keep a coherent motif when the spectrum changes little, instead of random cycling.
            if(!entry&&last!=null&&novelty<.075&&cue.Phrase%2!=0)palette=last.Palette;
            else if(last!=null&&palette.A==last.Palette.A&&palette.B==last.Palette.B&&novelty>=.075){
                palette=ChoreoPalette.Resolve(step,context,1);
                if(now.Energy<.3||cue.Section is MusicSection.Intro or MusicSection.Break)palette=new(palette.Name,palette.A,palette.A,ChoreoColorMode.Solid);
            }
            string reason=score.BeatConfidence<.08?"Ritmo incerto · atmosfera uniforme":entry?"Cambio di sezione":novelty>=.075?"Cambio di energia e spettro":"Continuità della frase";
            result.Add(new(cue.Phrase,cue.Start,cue.End,cue.Section,motif,palette,now.Energy,now.Bass,now.Mid,now.High,novelty,reason));
        }
        return new(result.ToArray());
    }
    public VisualPhrase? At(double time){
        if(!double.IsFinite(time)||Phrases.Count==0||time<Phrases[0].Start||time>=Phrases[^1].End)return null;
        int lo=0,hi=Phrases.Count-1;while(lo<hi){int m=(lo+hi+1)/2;if(Phrases[m].Start<=time)lo=m;else hi=m-1;}return Phrases[lo];
    }
}
