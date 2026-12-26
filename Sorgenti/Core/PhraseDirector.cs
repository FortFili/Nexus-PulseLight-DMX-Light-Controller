namespace PulseLight.Core;

// Composition is deterministic for the same recording and cue list. The scores are
// derived from audio descriptors, not just the track ID or an effect carousel.
public readonly record struct PhraseFeatures(double Energy,double Bass,double Mid,double High,double Attacks,double Rise);
public static class PhraseDirector
{
    public static ConcertLook Choose(MusicSection section,PhraseFeatures f,int phrase,bool firstDrop,IReadOnlyList<ConcertLook> recent,uint seed){
        if(firstDrop)return ConcertLook.ImpactFan;
        if(section==MusicSection.Break)return ConcertLook.Release;
        (ConcertLook Look,double Weight)[] choices=section switch{
            MusicSection.Intro=>[(ConcertLook.Dawn,1-f.Energy),(ConcertLook.Silk,f.Mid+.25)],
            MusicSection.Build=>[(ConcertLook.RisingFan,.6+f.Rise),(ConcertLook.Tension,.55+f.Attacks)],
            MusicSection.Drop=>[(ConcertLook.DropExchange,.65+f.Bass),(ConcertLook.DropRelay,.65+f.Attacks),(ConcertLook.DropOrbit,.6+f.Mid),(ConcertLook.DropSplit,.55+f.High),(ConcertLook.DropCascade,.55+f.Attacks+.3*f.High),(ConcertLook.DropAnswer,.55+f.Mid+.2*f.Bass),(ConcertLook.DropFanOut,.55+f.Rise),(ConcertLook.Finale,.45+f.Energy)],
            _=>[(ConcertLook.CrossWash,.5+f.Bass),(ConcertLook.SplitColors,.5+f.Mid),(ConcertLook.TravelingWave,.5+f.Attacks),(ConcertLook.Drift,.5+1-f.Energy)]};
        // Small deterministic tie-breaker, with a large penalty for adjacent repetitions.
        uint hash=unchecked(seed+(uint)phrase*2654435761u);
        double Rank((ConcertLook Look,double Weight) x){uint h=unchecked((hash^(uint)x.Look)*16777619u);double penalty=0;for(int i=0;i<recent.Count;i++)if(recent[i]==x.Look)penalty=Math.Max(penalty,i==0 ? 2.0 : i==1 ? .8 : .4);return x.Weight+(h%997)/997.0*.24-penalty;}
        return choices.OrderByDescending(Rank).First().Look;
    }
}
public enum ZonePattern { Auto, Wash, Wave, Counter, Relay, Detail }
public static class ZoneComposer
{
    // Per-fixture overrides are evaluated on the common musical clock.
    public static (double Level,double Mix) Apply(ZonePattern mode,double level,double mix,double beat,int slot,int group,ConcertSample sample){
        double wave=.5+.5*Math.Cos(Math.Tau*(beat/8.0-slot/7.0));
        return mode switch{
            ZonePattern.Wash=>(.3+.35*sample.Energy,.25+.5*mix),
            ZonePattern.Wave=>(level*(.40+.60*wave),wave),
            ZonePattern.Counter=>(level*(.55+.45*(group==0?wave:1-wave)),1-mix),
            ZonePattern.Relay=>(level*(.25+.75*Math.Pow(wave,3)),mix),
            ZonePattern.Detail=>(level*(.45+.55*sample.High),mix),
            _=>(level,mix)};
    }
}
