namespace PulseLight.Core;

// Acoustic character, not a trained genre recognizer. All features come from
// the existing full-song analysis; no metadata, network, or output dependency.
public enum MusicalCharacter { Atmospheric, Melodic, Groove, Electronic, Cinematic, Mixed }
public sealed record MusicalIdentity(MusicalCharacter Character, double Confidence, double Tempo, double Energy, double Dynamics, double BassBalance, double RhythmConfidence)
{
    public string Label => Character switch { MusicalCharacter.Atmospheric=>"Atmosferico / chill", MusicalCharacter.Melodic=>"Melodico / pop", MusicalCharacter.Groove=>"Groove / ritmico", MusicalCharacter.Electronic=>"Elettronico / dance", MusicalCharacter.Cinematic=>"Cinematico / dinamico", _=>"Misto / adattivo" };
    public static MusicalIdentity Analyze(ConcertScore score, OfflineMusicMap? map=null)
    {
        double tempo=score.Bpm, rhythm=score.BeatConfidence;
        if(map!=null&&map.Valid(score.Duration)&&map.Beats.Length>=8){
            var intervals=map.Beats.Zip(map.Beats.Skip(1),(a,b)=>b-a).Where(x=>x>=.2&&x<=1.5).OrderBy(x=>x).ToArray();
            if(intervals.Length>=7){double mid=intervals[intervals.Length/2];tempo=60/mid;double deviation=intervals.Select(x=>Math.Abs(x-mid)).OrderBy(x=>x).ElementAt(intervals.Length/2);rhythm=Math.Max(rhythm,Math.Clamp(1-deviation/Math.Max(.001,mid),0,1)*.65);}
        }
        var samples=new List<ConcertSample>();for(double t=0;t<score.Duration;t+=.2)samples.Add(score.SampleAt(t));
        if(samples.Count==0)return new(MusicalCharacter.Mixed,0,tempo,0,0,0,rhythm);
        var e=samples.Select(x=>x.Energy).OrderBy(x=>x).ToArray();double energy=e.Average(),dyn=e[(int)((e.Length-1)*.85)]-e[(int)((e.Length-1)*.15)];
        double weight=Math.Max(.000001,samples.Sum(x=>x.Energy*x.Energy));
        double bass=samples.Sum(x=>x.BassShare*x.Energy*x.Energy)/weight,high=samples.Sum(x=>x.HighShare*x.Energy*x.Energy)/weight,midBand=Math.Clamp(1-bass-high,0,1);
        double balance=bass;double onsets=samples.Average(x=>x.Onset);
        double drops=score.Cues.Where(c=>c.Section==MusicSection.Drop).Sum(c=>c.End-c.Start)/Math.Max(1,score.Duration);
        double U(double x)=>Math.Clamp(x,0,1);
        var candidates=new (MusicalCharacter Kind,double Value)[]{
            (MusicalCharacter.Atmospheric, .45*(1-U(energy/.62))+.30*(1-rhythm)+.25*(1-U(onsets*5))),
            (MusicalCharacter.Melodic, .38*U(midBand/(Math.Max(.01,bass+high))*.9)+.32*(1-drops)+.30*(1-U(Math.Abs(tempo-105)/75))),
            (MusicalCharacter.Groove, .40*rhythm+.35*(1-U(Math.Abs(tempo-100)/65))+.25*U(balance*2)),
            (MusicalCharacter.Electronic, .35*rhythm+.25*U((tempo-100)/50)+.20*U(drops*2)+.20*U(balance*2)),
            (MusicalCharacter.Cinematic, .50*dyn+.28*(1-rhythm)+.22*U(midBand)),
        }.OrderByDescending(x=>x.Value).ToArray();
        double margin=candidates[0].Value-candidates[1].Value;
        var kind=margin<.045||energy<.015?MusicalCharacter.Mixed:candidates[0].Kind;
        return new(kind,kind==MusicalCharacter.Mixed?0:U(margin/.30),tempo,energy,dyn,balance,rhythm);
    }
}

internal static class MusicalColorStory
{
    static PaletteLook Mono(string n,string a)=>new(n,a,a,ChoreoColorMode.Solid);
    static PaletteLook Pair(string n,string a,string b)=>new(n,a,b,ChoreoColorMode.Split);
    static readonly PaletteLook[] Warm=[Mono("Ambra","#C88038"),Mono("Rosa polvere","#BD829A"),Mono("Crema","#DDD0B3"),Pair("Rame / malva","#C77745","#8755B9"),Mono("Bordeaux","#933F53"),Pair("Pesca / malva","#D9A48B","#8771A6"),Mono("Bianco caldo","#FFF0D6")];
    static readonly PaletteLook[] Cool=[Pair("Indaco / ambra","#6757B9","#F6CB86"),Pair("Corallo / turchese","#CD7055","#279F9D"),Pair("Blu / bianco","#405AB0","#FAF3E2")];
    static readonly PaletteLook[] Rhythm=[Mono("Rosso","#D13B45"),Mono("Oro","#D8A34B"),Pair("Viola / rosa","#7858B5","#E3A0CD"),Pair("Rosso / bianco","#D52C40","#FFF6EC"),Mono("Magenta","#BC4D9A"),Pair("Arancio / viola","#EF8033","#8846DE"),Pair("Ambra / crema","#DD9637","#FFF0D5")];
    public static PaletteLook[] Candidates(MusicalIdentity style, bool quiet){
        if(quiet)return Warm.Concat(Cool.Take(1)).Select(p=>Mono(p.Name,p.A)).Distinct().ToArray();
        return style.Character switch{
            MusicalCharacter.Atmospheric=>Warm.Concat(Cool).ToArray(), MusicalCharacter.Melodic=>Warm.Concat(Rhythm.Take(4)).Concat(Cool).ToArray(), MusicalCharacter.Cinematic=>Warm.Concat(Cool.Take(2)).ToArray(), MusicalCharacter.Groove=>Rhythm.Concat(Warm).Concat(Cool.Take(1)).ToArray(), MusicalCharacter.Electronic=>Rhythm.Concat(Warm).Concat(Cool).ToArray(), _=>Rhythm.Concat(Warm).Concat(Cool).ToArray()};
    }
    public static double MotifCost(MusicalCharacter style, EditorialMotif motif)=>style switch{
        MusicalCharacter.Atmospheric=>motif is EditorialMotif.Wash or EditorialMotif.Breath or EditorialMotif.Ribbon or EditorialMotif.Resolve?-.55:.40,
        MusicalCharacter.Melodic=>motif is EditorialMotif.Ribbon or EditorialMotif.Diagonal or EditorialMotif.Wash?-.40:0,
        MusicalCharacter.Groove=>motif is EditorialMotif.Answer or EditorialMotif.Counterpoint or EditorialMotif.Staircase?-.45:0,
        MusicalCharacter.Electronic=>motif is EditorialMotif.CenterOut or EditorialMotif.OutsideIn or EditorialMotif.Ensemble or EditorialMotif.Answer?-.42:0,
        MusicalCharacter.Cinematic=>motif is EditorialMotif.Wash or EditorialMotif.Resolve or EditorialMotif.CenterOut?-.38:0,
        _=>0};
}
