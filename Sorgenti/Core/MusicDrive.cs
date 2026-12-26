namespace PulseLight.Core;

// Acoustic character by phrase, not semantic genre recognition. The ratios use
// unnormalized filter powers; energy remains relative to the whole recording.
public enum DriveKind { Quiet, Melodic, Groove, BassDriven, Electronic }
public sealed record DriveProfile(int Phrase,double Start,double End,DriveKind Kind,double Energy,double BassShare,double HighShare,double AttackActivity){
    public string Label=>Kind switch{DriveKind.BassDriven=>"Bass-driven",DriveKind.Electronic=>"Electronic / club",DriveKind.Groove=>"Groove",DriveKind.Melodic=>"Melodico",_=>"Atmosferico"};
}
public static class MusicDrive {
    // Immutable in practice: private arrays, only indexed by DropArrangement.
    static readonly int[] BassSequence=[13,0,19,1,15,6,17,10,18,20];
    static readonly int[] ElectronicSequence=[2,13,18,10,6,14,19,16,17,20];
    static readonly int[] GrooveSequence=[4,1,10,7,5,11,17,18];
    static readonly int[] MelodicSequence=[10,5,3,11,12,9];
    static readonly int[] QuietSequence=[8,10,5,9];
    public static DriveKind Classify(MusicSection section,double energy,double bassShare,double highShare,double attackActivity,double bpm,double rhythm){
        if(energy<.11||section==MusicSection.Break)return DriveKind.Quiet;
        if(bassShare>=.57&&((section is MusicSection.Drop or MusicSection.Build)||energy>=.48))return DriveKind.BassDriven;
        if((bpm>=115&&rhythm>=.16&&attackActivity>=.06)||(section==MusicSection.Drop&&energy>=.55&&attackActivity>=.12))return DriveKind.Electronic;
        if(rhythm>=.12&&attackActivity>=.055)return DriveKind.Groove;
        return energy<.23&&highShare<.20?DriveKind.Quiet:DriveKind.Melodic;
    }
    public static IReadOnlyList<DriveProfile> Analyze(ConcertScore score,CancellationToken ct=default){
        var profiles=new List<DriveProfile>();
        foreach(var cue in score.Cues){
            ct.ThrowIfCancellationRequested();
            double e=0,b=0,h=0,a=0,w=0;int n=0;
            for(double t=cue.Start;t<cue.End;t+=.10){var s=score.SampleAt(t);double weight=s.Energy*s.Energy;e+=s.Energy;b+=s.BassShare*weight;h+=s.HighShare*weight;w+=weight;a+=s.Onset;n++;}
            double energy=e/Math.Max(1,n),bass=b/Math.Max(.000001,w),high=h/Math.Max(.000001,w),attacks=a/Math.Max(1,n);
            profiles.Add(new(cue.Phrase,cue.Start,cue.End,Classify(cue.Section,energy,bass,high,attacks,score.Bpm,score.BeatConfidence),energy,bass,high,attacks));
        }
        return Array.AsReadOnly(profiles.ToArray());
    }
    public static DriveKind Effective(DriveKind kind,MusicStyle style,MusicSection section)=>style switch{
        MusicStyle.Chill=>DriveKind.Quiet,
        MusicStyle.Cinematic=>kind==DriveKind.Quiet?kind:DriveKind.Melodic,
        MusicStyle.Club or MusicStyle.Festival when (section is MusicSection.Drop or MusicSection.Build)=>kind==DriveKind.BassDriven?kind:DriveKind.Electronic,
        _=>kind};
    public static bool Driving(DriveKind kind)=>kind is DriveKind.BassDriven or DriveKind.Electronic;
    public static (int Motif,double Clock) DropArrangement(double sectionBeat,DriveKind kind){
        double b=Math.Max(0,sectionBeat);
        if(b<4)return (9,b);
        var sequence=kind switch{
            DriveKind.BassDriven=>BassSequence,
            DriveKind.Electronic=>ElectronicSequence,
            DriveKind.Groove=>GrooveSequence,
            DriveKind.Melodic=>MelodicSequence,
            _=>QuietSequence};
        double measure=Driving(kind)?8:12;
        double elapsed=b-4;int phase=(int)Math.Floor(elapsed/measure);
        return(sequence[phase%sequence.Length],elapsed-phase*measure);
    }
}
