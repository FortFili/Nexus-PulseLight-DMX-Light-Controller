using static PulseLight.Core.PulseMotif;
namespace PulseLight.Core;

// The order of each bank is deliberate. Intros use broad washes, grooves
// favor a moving lead, builds tighten and each successive drop changes direction.
public static class PulseArrangement {
    static readonly PulseMotif[] soft=[Breath,Wave,Mirror,Fan,Sunrise,Orbit,Tide,Pendulum];
    static readonly PulseMotif[] melody=[Wave,Duet,Echo,Comet,Orbit,Pendulum,Mirror,Breath,Sunrise];
    static readonly PulseMotif[] groove=[Solo,Counter,Ripple,Relay,Steps,Bounce,Echo,Duet,Split,Skip];
    static readonly PulseMotif[] dance=[Blade,Zigzag,Wake,Skip,Split,Cross,Counter,Shards,Comet,Orbit];
    static readonly PulseMotif[] cinema=[Tide,Sunrise,Tunnel,Fan,Mirror,Wave,Iris,Blade,Breath];
    static readonly PulseMotif[] mixed=[Solo,Wave,Echo,Comet,Steps,Cross,Bounce,Tunnel,Zigzag,Duet];
    static readonly PulseMotif[] climb=[Steps,Tunnel,Iris,Blade,Counter,Orbit,Triplet,Shards];
    static readonly PulseMotif[] punch=[Shards,Blade,Triplet,Counter,Split,Orbit,Cross,Zigzag,Wake,Relay];
    static readonly PulseMotif[] rolling=[Duet,Orbit,Tide,Pendulum,Bounce,Ripple,Comet,Steps,Mirror];
    static readonly PulseMotif[] light=[Sunrise,Wave,Duet,Tunnel,Fan,Comet,Breath,Echo];

    public static PulseMotif Choose(MusicalCharacter character,MusicSection section,
        int bar,int dropNumber,double strength){
        PulseMotif[] bank=section switch{
            MusicSection.Intro or MusicSection.Break=>soft,
            MusicSection.Build=>climb,
            MusicSection.Drop=>strength>=.72?punch:strength>=.46?rolling:light,
            _=>character switch{
                MusicalCharacter.Atmospheric=>soft,MusicalCharacter.Melodic=>melody,
                MusicalCharacter.Groove=>groove,MusicalCharacter.Electronic=>dance,
                MusicalCharacter.Cinematic=>cinema,_=>mixed}
        };
        int offset=section==MusicSection.Drop?dropNumber*3+(int)character:0;
        return bank[(bar+offset)%bank.Length];
    }

    public static MusicalCharacter Resolve(MusicStyle style,MusicalCharacter measured)=>style switch{
        MusicStyle.Chill=>MusicalCharacter.Atmospheric,
        MusicStyle.Cinematic=>MusicalCharacter.Cinematic,
        MusicStyle.Club or MusicStyle.Festival=>MusicalCharacter.Electronic,
        _=>measured
    };

    // Use whole-phrase density as well as local attack peaks. A single loud
    // snare in a soft verse should not turn every following beat into a drop.
    public static double Strength(ConcertScore score,ConcertCue cue){
        double sum=0,peak=0;int n=0;
        for(double t=cue.Start;t<cue.End;t+=.08){
            var s=score.SampleAt(t);
            double hit=.55*s.Energy+.30*s.Bass+.15*s.Onset;
            sum+=hit;peak=Math.Max(peak,hit);n++;
        }
        return Math.Clamp(.48*cue.Energy+.24*sum/Math.Max(1,n)+.28*peak,0,1);
    }

    public static bool Accent(MusicalCharacter character,MusicSection section,
        double strength,int beat,bool strong,bool attack){
        if(!strong||section is MusicSection.Intro or MusicSection.Break)return false;
        if(section==MusicSection.Drop)return strength>=.60&&(attack||beat%2==0);
        if(section==MusicSection.Build)return attack||beat%2==0;
        if(character==MusicalCharacter.Atmospheric)return false;
        if(character==MusicalCharacter.Electronic||character==MusicalCharacter.Groove)
            return beat%2==0||attack;
        return beat%4==0||attack&&strength>.60;
    }
}
