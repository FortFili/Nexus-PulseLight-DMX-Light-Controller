using System;
using System.Collections.Generic;
using System.Linq;
namespace PulseLight.Core;

// The DMX score is the ONLY musical clock. NEXUS receives a separate, bounded
// relay lane; no DMX frame/channel or NEXUS CH7/CH8 is reused for this lane.
public enum NexusPattern {
    Automatic, Quiet, Cassoni, Alternating, Wide, All, SavedScene, Off,
    GiroSingolo, Rimbalzo, Specchio, Onda, Incrocio, CoppieEsterne,
    Salita, Discesa, CassoniInSequenza, DueCassoni, TreCoppie,
    PareteDiLuce, CascataLarga, AperturaLarga, TaglioLaterale,
    Staffetta, Incontro, RispostaMobile,
    VorticeRapido, FlashDrop, ZigZag, Triplette, Tunnel, Diagonali, BattitoDoppio, MobileKick,
    NexusRadar, NexusScacchiera, NexusOrbita, NexusScintille, NexusRiempimento, NexusPariDispari,
    NexusRespiro, NexusDoppioGiro, NexusKnightRider, NexusEsplosione, NexusBinario,
    NexusHeartbeat, NexusPolizia, NexusCountdown, NexusMetronomo, NexusTsunami, NexusRave,
    NexusFiammaLenta, NexusDna, NexusSosMorse, NexusDiscoteca, NexusRaveParty, NexusSinusoide,
    // 2.2.9: strobo e inseguimenti rapidi per i relè (limite fisico: riaccensione dopo 100 ms sul canale KEYS)
    StroboRele, StroboAlternato, StroboCoppie, Raffica, ScintillaRapida, DoppioRimbalzo
}

public sealed record NexusCue(double Time, double End, byte Kitchen, byte Mobile,
                              int Phrase, MusicSection Section, string Name, bool DropEntry);
public sealed class NexusCuePlan {
    readonly NexusCue[] cues, drops;
    public IReadOnlyList<NexusCue> Cues => cues;
    public double Duration { get; }
    public string TrackId { get; }
    public NexusCuePlan(string trackId, double duration, IEnumerable<NexusCue> events) {
        TrackId=trackId;Duration=duration;cues=events.OrderBy(e=>e.Time).ToArray();
        drops=cues.Where(c=>c.DropEntry).ToArray();
    }
    static int FirstAfter(NexusCue[] lane,double pos){
        int lo=0,hi=lane.Length;
        while(lo<hi){int mid=lo+(hi-lo)/2;if(lane[mid].Time<=pos)lo=mid+1;else hi=mid;}
        return lo;
    }
    public NexusCue? NextCue(double pos){int i=FirstAfter(cues,pos);return i<cues.Length?cues[i]:null;}
    public NexusCue? NextDrop(double pos){int i=FirstAfter(drops,pos);return i<drops.Length?drops[i]:null;}
    public NexusCue At(double pos) {
        if(cues.Length==0 || !double.IsFinite(pos)||pos<cues[0].Time||pos>=Duration)
            return new(0,0,0,0,0,MusicSection.Listening,"Spento",false);
        var cue=cues[FirstAfter(cues,pos)-1];
        return pos<cue.End?cue:cue with{Kitchen=0,Mobile=0,DropEntry=false};
    }
    public static NexusCuePlan Compose(string trackId,ConcertScore score,
                IReadOnlyDictionary<int,NexusPattern>? assignments=null,double minimumHold=.38,
                IReadOnlyDictionary<int,(byte Kitchen,byte Mobile)>? linkedScenes=null,
                double rapidDropHold=0) {
        if(score.Cues.Count==0||score.Duration<=0) throw new ArgumentException("Score non valida");
        assignments??=new Dictionary<int,NexusPattern>();
        // A fast, monotonic light lane independent of the 50-ms WPF frame timer.
        // On confident beats, interpolate subdivisions anchored to actual beats;
        // otherwise keep the effects moving on a deterministic phrase grid.
        // Never generate events closer than the ESP hardware minimum.
        if(!double.IsFinite(minimumHold)||minimumHold<.10||minimumHold>10.0)
            throw new ArgumentOutOfRangeException(nameof(minimumHold));
        if(rapidDropHold!=0&&(!double.IsFinite(rapidDropHold)||rapidDropHold<.10||rapidDropHold>minimumHold))
            throw new ArgumentOutOfRangeException(nameof(rapidDropHold));
        bool reliable=score.BeatConfidence>=.18 && score.Beats.Count>=3;
        bool RapidZone(double t){
            if(rapidDropHold==0||t<0||t>=score.Duration)return false;
            var cue=score.CueAt(t);
            return cue.Section==MusicSection.Drop&&t>=cue.Start&&t<Math.Min(cue.End,cue.Start+1.5)-1e-8;
        }
        double Spacing(double from,double to)=>RapidZone(from)||RapidZone(to)?rapidDropHold:minimumHold;
        var candidates=new List<double>{0};
        void Subdivide(double start,double end,double minimum){
            int parts=Math.Max(1,(int)Math.Floor((end-start)/minimum+1e-8));
            for(int k=0;k<parts;k++)candidates.Add(start+(end-start)*k/parts);
        }
        foreach(var phrase in score.Cues){
            // Anchor to the actual section entry. Four-beat spans allow a 340 ms
            // relay to make five changes in a 2 s bar instead of only four.
            double anchor=phrase.Start;
            if(reliable){
                int first=Math.Max(0,score.BeatIndex(anchor+1e-8)+4);
                for(int i=first;i<score.Beats.Count&&score.Beats[i]<phrase.End;i+=4){
                    double end=score.Beats[i];
                    if(end-anchor<minimumHold)continue;
                    Subdivide(anchor,end,minimumHold);anchor=end;
                }
            }
            // Covers the start, the tail and any hole in a sparse beat grid.
            Subdivide(anchor,phrase.End,minimumHold);
            if(rapidDropHold>0&&phrase.Section==MusicSection.Drop){
                // Dense, short bursts only during the first 1.5 seconds of a
                // confirmed musical DROP; no changes to CH7 / CH8 are possible.
                double fastEnd=Math.Min(phrase.End,phrase.Start+1.5);
                Subdivide(phrase.Start,fastEnd,rapidDropHold);
            }
        }
        var ordered=candidates.Where(t=>double.IsFinite(t)&&t>=0&&t<score.Duration)
            .Distinct().OrderBy(t=>t).ToArray();
        var positions=new List<double>();
        foreach(double t in ordered){
            if(positions.Count==0){positions.Add(t);continue;}
            double previous=positions[^1];
            if(t-previous>=Spacing(previous,t)-1e-8){positions.Add(t);continue;}
            // Preserve a drop/section entry when it does not introduce a
            // short interval with the preceding emitted event.
            var before=score.CueAt(Math.Max(0,t-.005));
            var after=score.CueAt(t);
            bool boundary=after.Phrase!=before.Phrase;
            if(boundary&&positions.Count>1&&t-positions[^2]>=Spacing(positions[^2],t)-1e-8)
                positions[^1]=t;
        }
        // A short phrase can shift a nearby boundary. Fill any space that still
        // fits two legal steps, without moving the real drop or phrase marker.
        var filled=new List<double>(positions.Count);
        for(int i=0;i<positions.Count;i++){
            double start=positions[i],end=i+1<positions.Count?positions[i+1]:score.Duration;
            double localHold=RapidZone(start)?rapidDropHold:minimumHold;
            int steps=Math.Max(1,(int)Math.Floor((end-start)/localHold+1e-8));
            for(int k=0;k<steps;k++)filled.Add(start+(end-start)*k/steps);
        }
        positions=filled;
        var events=new List<NexusCue>();
        double dropStart=0,dropBeat=0;
        int dropStep=0,flashStep=0,lastBar=-1;
        bool wasFlashing=false;
        for(int i=0;i<positions.Count;i++){
            double t=positions[i];
            var phrase=score.CueAt(t);
            assignments.TryGetValue(phrase.Phrase,out var overridePattern);
            bool newPhrase=events.Count==0||events[^1].Phrase!=phrase.Phrase;
            bool entersDrop=newPhrase&&score.IsDropStart(phrase.Phrase);
            if(entersDrop){dropStart=phrase.Start;dropStep=0;dropBeat=score.BeatPosition(dropStart);lastBar=-1;}
            else if(phrase.Section==MusicSection.Drop)dropStep++;
            int phraseBar=(int)Math.Max(0,Math.Floor((score.BeatPosition(t)-score.BeatPosition(phrase.Start))/4));
            var pattern=overridePattern==NexusPattern.Automatic ?
                Default(phrase.Section,phrase.Phrase+(int)phrase.Look+phraseBar) : overridePattern;
            double localBeat=reliable?score.BeatPosition(t)-dropBeat:(t-dropStart)*score.Bpm/60;
            int bar=(int)Math.Floor(Math.Max(0,localBeat+1e-8)/4);
            bool openingHalf=localBeat-bar*4<2-1e-8;
            if(overridePattern==NexusPattern.Automatic&&phrase.Section==MusicSection.Drop&&
               (dropStep<2||openingHalf))pattern=NexusPattern.FlashDrop;
            if(overridePattern==NexusPattern.Automatic&&phrase.Section==MusicSection.Drop&&
                bar==0&&!openingHalf&&dropStep>=2)pattern=NexusPattern.StroboAlternato;
            bool flashing=pattern==NexusPattern.FlashDrop;
            // Each automatic burst starts on, then alternates all participating
            // lights with darkness. An explicit FlashDrop runs for the whole cue.
            if(flashing){
                if(!wasFlashing||entersDrop||overridePattern==NexusPattern.Automatic&&bar!=lastBar)flashStep=0;
                else flashStep++;
            }
            wasFlashing=flashing;lastBar=bar;
            int step=i;
            byte mask=pattern switch {
                NexusPattern.Off=>0,
                NexusPattern.Quiet=>(byte)(step%3==0?0x03:step%3==1?0x0C:0x30),
                NexusPattern.Cassoni=>(byte)(step%3==0?0x03:step%3==1?0x0C:0x30),
                NexusPattern.Alternating=>(byte)(step%4==0?0x33:step%4==1?0x0F:step%4==2?0x3C:0x36),
                NexusPattern.Wide=>(byte)(step%4==0?0x3F:step%4==1?0x1B:step%4==2?0x36:0x3F),
                NexusPattern.All=>0x3F,
                // Adapted from NEXUS 3.8.0 motif vocabulary; relays are
                // deliberately scheduled at the slower mechanical tempo.
                NexusPattern.GiroSingolo=>(byte)(1<<(step%6)),
                NexusPattern.Rimbalzo=>NexusLiveEffects.Kitchen(NexusPattern.Rimbalzo,step),
                NexusPattern.Specchio=>(byte)(step%3==0?0x21:step%3==1?0x12:0x0C),
                NexusPattern.Onda=>(byte)(step%4==0?0x07:step%4==1?0x0E:step%4==2?0x1C:0x38),
                NexusPattern.Incrocio=>(byte)(step%4==0?0x21:step%4==1?0x12:step%4==2?0x0C:0x33),
                NexusPattern.CoppieEsterne=>(byte)(step%3==0?0x21:step%3==1?0x12:0x0C),
                NexusPattern.Salita=>(byte)(step%6==0?1:step%6==1?3:step%6==2?7:step%6==3?15:step%6==4?31:63),
                NexusPattern.Discesa=>(byte)(step%6==0?32:step%6==1?48:step%6==2?56:step%6==3?60:step%6==4?62:63),
                NexusPattern.CassoniInSequenza=>(byte)(step%3==0?3:step%3==1?12:48),
                NexusPattern.DueCassoni=>(byte)(new byte[]{15,60,51,60,15,51}[step%6]),
                NexusPattern.TreCoppie=>(byte)(new byte[]{3,15,63,60,48,51}[step%6]),
                NexusPattern.PareteDiLuce=>(byte)(new byte[]{63,51,63,60,63,15}[step%6]),
                NexusPattern.CascataLarga=>(byte)(new byte[]{3,15,63,60,48,51}[step%6]),
                NexusPattern.AperturaLarga=>(byte)(new byte[]{12,30,63,51}[step%4]),
                NexusPattern.TaglioLaterale=>(byte)(new byte[]{7,31,56,62,28,14}[step%6]),
                NexusPattern.Staffetta=>(byte)(new byte[]{3,12,48,51,60,15}[step%6]),
                NexusPattern.Incontro=>(byte)(new byte[]{33,18,12,30,63}[step%5]),
                NexusPattern.RispostaMobile=>(byte)(new byte[]{15,51,60,63}[step%4]),
                NexusPattern.VorticeRapido=>(byte)(new byte[]{3,6,12,24,48,33}[step%6]),
                NexusPattern.FlashDrop=>NexusLiveEffects.Kitchen(NexusPattern.FlashDrop,flashStep),
                NexusPattern.ZigZag=>(byte)(new byte[]{1,32,2,16,4,8}[step%6]),
                NexusPattern.Triplette=>(byte)(new byte[]{7,56,28,35,14,49}[step%6]),
                NexusPattern.Tunnel=>(byte)(new byte[]{33,51,63,30,12,0}[step%6]),
                NexusPattern.Diagonali=>(byte)(new byte[]{37,26,41,22,44,19}[step%6]),
                NexusPattern.BattitoDoppio=>(byte)(new byte[]{63,0,63,18,0,36}[step%6]),
                NexusPattern.MobileKick=>(byte)(new byte[]{15,48,51,12,63,3}[step%6]),
                NexusPattern.SavedScene=>linkedScenes!=null&&linkedScenes.TryGetValue(phrase.Phrase,out var scene)?scene.Kitchen:(byte)0,
                _=>pattern.ToString().StartsWith("Nexus",StringComparison.Ordinal)||NexusLiveEffects.IsFast(pattern)
                    ?NexusLiveEffects.Kitchen(pattern,step):(byte)0
            };
            // A new drop gets a full-stage impact. Never encode fog in this mask.
            bool dropEntry=entersDrop;
            if(dropEntry&&pattern is not (NexusPattern.Off or NexusPattern.SavedScene))mask=0x3F;
            bool mobile=(pattern is NexusPattern.Wide or NexusPattern.All or NexusPattern.RispostaMobile or
                        NexusPattern.FlashDrop or NexusPattern.Tunnel or NexusPattern.StroboRele or NexusPattern.Raffica || dropEntry ||
                        ((pattern==NexusPattern.MobileKick||pattern==NexusPattern.VorticeRapido||
                          pattern==NexusPattern.Diagonali)&&step%2==0) ||
                        (phrase.Section==MusicSection.Groove&&step%4==0)) &&mask!=0;
            if(overridePattern==NexusPattern.Automatic&&pattern!=NexusPattern.Off){
                // During automatic drop rests leave a pair on stage. Explicit
                // FlashDrop, Off, linked scenes and real silence are unmodified.
                if(mask==0)mask=(byte)(3<<(2*(step%3)));
                if((mask&(mask-1))==0)mask|=(byte)(((mask<<3)|(mask>>3))&63);
                mobile=dropEntry||phrase.Section switch{
                    MusicSection.Drop=>step%3!=2,
                    MusicSection.Build=>step%4<2,
                    MusicSection.Groove=>step%4==0||step%4==1&&phrase.Energy>.55,
                    _=>step%8<2
                };
            }
            if(pattern==NexusPattern.SavedScene){mobile=linkedScenes!=null&&linkedScenes.TryGetValue(phrase.Phrase,out var sceneMask)&&sceneMask.Mobile!=0;}
            // The interval ends on the NEXT EMITTED event, not on a beat
            // that was skipped. Otherwise the relay turns off between events.
            double end=i+1<positions.Count?positions[i+1]:score.Duration;
            // ONLY six lights: CH7 fog and CH8 extra are NOT relay music data.
            if(PreparedAudioSilence.IsQuiet(score,t)){mask=0;mobile=false;}
            events.Add(new NexusCue(t,end,(byte)(mask&0x3F),(byte)(mobile?1:0),
                     phrase.Phrase,phrase.Section,pattern.ToString(),dropEntry));
        }
        return new NexusCuePlan(trackId,score.Duration,events);
    }
    static NexusPattern Default(MusicSection section,int phrase)=>section switch {
        MusicSection.Intro=>phrase%2==0?NexusPattern.Quiet:NexusPattern.Onda,
        MusicSection.Groove=>new[]{NexusPattern.Staffetta,NexusPattern.Alternating,NexusPattern.ZigZag,NexusPattern.Onda,NexusPattern.Incontro,NexusPattern.DueCassoni}[phrase%6],
        MusicSection.Build=>new[]{NexusPattern.Salita,NexusPattern.DoppioRimbalzo,NexusPattern.Triplette,NexusPattern.StroboCoppie}[phrase%4],
        MusicSection.Drop=>new[]{NexusPattern.StroboRele,NexusPattern.VorticeRapido,NexusPattern.Raffica,NexusPattern.Diagonali,NexusPattern.StroboAlternato,NexusPattern.Tunnel,NexusPattern.ScintillaRapida,NexusPattern.PareteDiLuce}[phrase%8],
        MusicSection.Break=>NexusPattern.Quiet,
        _=>NexusPattern.Off};
}

// Pure score-crossing detector. Useful for testing actual scheduling without
// physical fog hardware or a WPF DispatcherTimer.
public static class NexusFogTimeline {
    public static NexusCue? CrossedDrop(NexusCuePlan? plan,double previous,double current,double lastEvent){
        if(plan==null||!double.IsFinite(previous)||!double.IsFinite(current)||
           previous<0||current<previous||current-previous>.70)return null;
        var cue=plan.NextDrop(Math.Max(previous+.0001,lastEvent+.001));
        return cue!=null&&cue.Time<=current+.001&&current-cue.Time<=.50?cue:null;
    }
}
