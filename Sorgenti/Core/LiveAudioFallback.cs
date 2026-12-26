using System;
using System.Collections.Generic;
using System.Linq;

namespace PulseLight.Core;

// NEXUS-compatible live envelope: no lookahead, no downloaded file and no
// competing song timecode. All fields are normalized [0,1] except clock/beats.
public sealed record DigitalMusicFrame(double Seconds, double Energy, double Bass,
    double Mid, double High, long Beats, bool Quiet, bool Impact) {
    // Optional live features: legacy eight-argument constructors remain valid.
    public double LastBeatAt {get;init;}=-1;
    public double LastImpactAt {get;init;}=-1;
    public double ImpactEnergy {get;init;}
    public double Kick {get;init;}
    public double Snare {get;init;}
    public double Hat {get;init;}
    public double Pulse {get;init;}
    public double Tempo {get;init;}
    public double BeatConfidence {get;init;}
    public int BarBeat {get;init;}
}


public sealed class DigitalMusicAnalyzer {
    // One analyzer for both ESP and DMX. Captured frames use a monotonic clock;
    // silence and lost WASAPI packets must never replay a previous hit.
    readonly object gate=new();
    double low,midLow,energyBase=.015,peak=.06,lastEnergy,lastBeat=-100,lastAt=-1;
    double bassRef=.018,midRef=.018,highRef=.018;
    double previousBass,previousMid,previousHigh,lastKick=-100,lastSnare=-100,lastHat=-100;
    double lastImpact=-1,impactEnergy;
    double period=.50,confidence,quietSince=-1;
    readonly Queue<double> intervals=new();
    long beats;
    DigitalMusicFrame latest=new(0,0,0,0,0,0,true,false);
    public DigitalMusicFrame Latest{get{lock(gate)return latest;}}
    public void Reset(){lock(gate)ResetFields();}
    void ResetFields(){low=midLow=0;energyBase=.015;peak=.06;lastEnergy=0;
        lastImpact=-1;impactEnergy=0;lastBeat=lastKick=lastSnare=lastHat=-100;lastAt=-1;
        bassRef=midRef=highRef=.018;previousBass=previousMid=previousHigh=0;
        period=.50;confidence=0;quietSince=-1;intervals.Clear();beats=0;
        latest=new(0,0,0,0,0,0,true,false);
    }
    public DigitalMusicFrame Observe(ReadOnlySpan<float> samples,int rate,double at){lock(gate){
        if(samples.Length==0||rate<8000||rate>384000||!double.IsFinite(at))return latest;
        if(lastAt>=0&&(at<lastAt||at-lastAt>2))ResetFields();
        double dt=lastAt<0?.035:Math.Clamp(at-lastAt,.005,.20);lastAt=at;
        // Split audio energy into low-frequency kick, mid-frequency backbeat,
        // and high-frequency percussion envelopes without extra dependencies.
        double a=1-Math.Exp(-2*Math.PI*180/rate),b=1-Math.Exp(-2*Math.PI*2200/rate);
        double total=0,bassPower=0,midPower=0,highPower=0;
        foreach(float raw in samples){double v=float.IsFinite(raw)?Math.Clamp(raw,-1f,1f):0;
            low+=a*(v-low);midLow+=b*(v-midLow);
            double bass=low,mids=midLow-low,high=v-midLow;
            total+=v*v;bassPower+=bass*bass;midPower+=mids*mids;highPower+=high*high;
        }
        double rms=Math.Sqrt(total/samples.Length),bassRms=Math.Sqrt(bassPower/samples.Length),
            midRms=Math.Sqrt(midPower/samples.Length),highRms=Math.Sqrt(highPower/samples.Length);
        peak=Math.Max(Math.Max(rms,peak*Math.Exp(-dt/3)),.007);
        bassRef=Math.Max(Math.Max(bassRms,bassRef*Math.Exp(-dt/2.5)),.004);
        midRef=Math.Max(Math.Max(midRms,midRef*Math.Exp(-dt/2.5)),.004);
        highRef=Math.Max(Math.Max(highRms,highRef*Math.Exp(-dt/2.5)),.004);
        double energy=Math.Clamp(rms/Math.Max(.007,peak)*.85,0,1);
        double bassLevel=Math.Clamp(bassRms/bassRef,0,1),midLevel=Math.Clamp(midRms/midRef,0,1),
            highLevel=Math.Clamp(highRms/highRef,0,1);
        energyBase+=(energy-energyBase)*(1-Math.Exp(-dt/1.1));
        bool quiet=rms<.004;
        if(quiet){
            if(quietSince<0)quietSince=at;
            if(at-quietSince>1.0){
                // A long breakdown is not evidence that the old tempo is
                // still valid; start a fresh beat phrase on the next transient.
                confidence=0;intervals.Clear();lastBeat=-100;beats=0;
            }
        }else quietSince=-1;
        // Relative positive differences (multi-band spectral-flux proxy) detect
        // attacks without blindly treating sustained bass as a new drum hit.
        double kickFlux=Math.Max(0,bassLevel-previousBass);
        double snareFlux=Math.Max(0,midLevel-previousMid);
        double hatFlux=Math.Max(0,highLevel-previousHigh);
        double rise=Math.Max(0,energy-lastEnergy);
        bool kick=!quiet&&bassRms>.008&&bassLevel>.32&&
            (kickFlux>.16||(kickFlux>.065&&rise>.085))&&at-lastKick>.20;
        bool snare=!quiet&&midRms>.008&&midLevel>.33&&
            (snareFlux>.20||(snareFlux>.095&&rise>.12))&&at-lastSnare>.17;
        bool hat=!quiet&&highRms>.006&&highLevel>.30&&hatFlux>.22&&at-lastHat>.11;
        if(kick)lastKick=at;if(snare)lastSnare=at;if(hat)lastHat=at;
        double kickHit=kick?Math.Clamp(.50+kickFlux*1.8,0,1):0;
        double snareHit=snare?Math.Clamp(.45+snareFlux*1.6,0,1):0;
        double hatHit=hat?Math.Clamp(.35+hatFlux*1.3,0,1):0;
        bool onset=!quiet&&at-lastBeat>.23&&
            (kick||snare||energy>Math.Max(.20,energyBase*1.24)&&rise>.095);
        if(onset){
            if(lastBeat>=0){double interval=at-lastBeat;
                if(interval>=.24&&interval<=1.2){intervals.Enqueue(interval);
                    if(intervals.Count>10)intervals.Dequeue();
                    var sorted=intervals.OrderBy(x=>x).ToArray();
                    double median=sorted[sorted.Length/2];
                    // Do not jump the visual beat estimate on a single fill.
                    if(intervals.Count<3||Math.Abs(interval-period)<period*.55)
                        period=Math.Clamp(period*.77+median*.23,.25,1.0);
                    confidence=Math.Clamp(intervals.Count/7.0,0,1);
                }
            }
            lastBeat=at;beats++;
        }
        bool impact=onset&&(kickHit>.60||energy>.76&&bassLevel>.55);
        if(impact){lastImpact=at;impactEnergy=energy;}
        if(quiet)lastImpact=-1;
        lastEnergy=energy;
        previousBass=bassLevel;previousMid=midLevel;previousHigh=highLevel;
        double pulse=lastBeat>=0?Math.Exp(-Math.Max(0,at-lastBeat)/.115):0;
        latest=new(at,quiet?0:energy,quiet?0:bassLevel,quiet?0:midLevel,
            quiet?0:highLevel,beats,quiet,impact){
            Kick=quiet?0:kickHit,Snare=quiet?0:snareHit,Hat=quiet?0:hatHit,
            LastImpactAt=lastImpact,ImpactEnergy=impactEnergy,LastBeatAt=lastBeat,
            Pulse=quiet?0:pulse,Tempo=intervals.Count>=3?60/period:0,
            BeatConfidence=confidence,BarBeat=beats==0?0:(int)((beats-1)%4)
        };
        return latest;
    }}
}

public static class DigitalMusicLooks {
    public static readonly string[] Styles={"Festival", "Techno", "Breakbeat", "Trance", "Melodico", "Minimal", "Atmosfera", "NEXUS classico"};
    public static string Style(string? name)=>Styles.Contains(name,StringComparer.Ordinal)?name!:"Festival";
    static double Unit(double value)=>double.IsFinite(value)?Math.Clamp(value,0,1):0;
    static byte Bit(int n)=>(byte)(1<<((n%6+6)%6));
    // Purpose-built stage patterns. CH7 fog, CH8 extra and mobile CH2
    // are NEVER expressible as a returned musical mask.
    public static (byte Kitchen,byte Mobile) Esp(DigitalMusicFrame frame,int stepMs,
        string style="Festival",double response=1.0,int mobileStepMs=0){
        if(frame.Quiet||frame.Energy<.045)return (0,0);
        style=Style(style);response=Math.Clamp(double.IsFinite(response)?response:1,.5,1.6);
        long step=(long)Math.Floor(Math.Max(0,frame.Seconds)*1000/Math.Clamp(stepMs,100,2000));
        long mobileStep=(long)Math.Floor(Math.Max(0,frame.Seconds)*1000/
            Math.Clamp(mobileStepMs>0?mobileStepMs:stepMs,100,2000));
        int phase=(int)((step+frame.Beats)%6);int bar=frame.BarBeat;
        double energy=Unit(frame.Energy*response);
        bool kick=frame.Kick>.45||frame.Impact||frame.Pulse>.70&&frame.Bass>.65;
        bool backbeat=frame.Snare>.45;
        byte kitchen;byte mobile=0;
        switch(style){
            case "NEXUS classico":
                var p=frame.Impact?NexusPattern.FlashDrop:
                    frame.Bass>.65?NexusPattern.NexusDiscoteca:
                    frame.Mid>.60?NexusPattern.NexusRadar:NexusPattern.NexusRespiro;
                kitchen=NexusLiveEffects.Kitchen(p,step);
                mobile=NexusLiveEffects.Mobile(p,mobileStep);
                break;
            case "Techno":
                // alternating paired low-bass strobes vs clean counter-pair rests
                kitchen=kick?(byte)(bar%2==0?0x15:0x2a):
                    backbeat?(byte)(step%2==0?0x09:0x24):
                    (byte)(energy>.54?Bit(phase):0);
                mobile=(byte)(kick&&mobileStep%2==0?1:0);
                break;
            case "Breakbeat":
                // Off-beat answers rather than an uninterrupted chase.
                kitchen=(byte)(kick?(Bit(phase)|Bit(phase+3)):
                    backbeat?(Bit(phase+1)|Bit(phase+4)):
                    frame.Hat>.45&&step%3==0?Bit(phase+2):
                    energy>.60&&step%4==0?Bit(phase):0);
                mobile=(byte)(kick&&mobileStep%3==0?1:0);
                break;
            case "Trance":
                // Continuous melodic motion with an accent on the first beat.
                kitchen=(byte)(Bit(phase)|Bit(phase+1)|
                    (bar==0&&kick?Bit(phase+3):0));
                mobile=(byte)((bar==0&&kick||frame.Impact)&&mobileStep%2==0?1:0);
                break;
            case "Melodico":
                kitchen=(byte)(Bit(phase)|Bit(phase+2));
                if(backbeat)kitchen=(byte)(kitchen|Bit(phase+4));
                mobile=(byte)(kick&&mobileStep%3==0?1:0);
                break;
            case "Minimal":
                kitchen=(byte)(kick?Bit(phase):backbeat?Bit(phase+3):
                    energy>.76&&step%4==0?Bit(phase+1):0);
                mobile=(byte)(kick&&bar==0?1:0);
                break;
            case "Atmosfera":
                kitchen=(byte)(energy>.65?(step%6<3?0x09:0x24):
                    energy>.28?(step%8<4?0x01:0x10):0);
                mobile=(byte)(kick&&energy>.7?1:0);
                break;
            default: // Festival: kick lead, snare answer, hats fill
                kitchen=kick?(byte)(Bit(phase)|Bit(phase+3)):
                    backbeat?(byte)(step%2==0?0x12:0x24):
                    frame.Hat>.45?Bit(phase):
                    (byte)(energy>.42?Bit(phase):0);
                if(frame.Impact)kitchen=(byte)(step%2==0?0x15:0x2a);
                mobile=(byte)((kick||frame.Impact)&&mobileStep%2==0?1:0);
                break;
        }
        // The short transient is an accent on a running group, never the only
        // opportunity for a relay to light between two UI samples.
        if(style is "Festival" or "Techno" or "Breakbeat" or "Trance" or "Melodico"){
            double age=frame.Seconds-frame.LastBeatAt;
            bool recent=frame.LastBeatAt>=0&&age>=0&&age<.13;
            bool hit=kick||backbeat||recent;
            int k=(int)(step%6);
            byte pair=(byte)(Bit(k)|Bit(k+3));
            byte body=style switch{
                "Techno"=>(byte)(step%2==0?0x15:0x2a),
                "Breakbeat"=>pair,
                "Melodico"=>(byte)(3<<(int)(step%3*2)),
                "Trance"=>(byte)(Bit(k)|Bit(k+1)),
                _=>(byte)(Bit(k)|Bit(k+1)|Bit(k+2))
            };
            kitchen=(byte)(energy<.22&&!hit?pair:hit?body|kitchen:body);
            if(hit&&energy>.62)kitchen|=pair;
            // Keep the mobile answer audible to the slower sample-and-hold lane.
            int pulseLength=energy>.62?2:1;
            if(style!="Techno"||!kick)
                mobile=(byte)((hit&&mobileStep%2==0||mobileStep%4<pulseLength)?1:0);
        }
        return ((byte)(kitchen&0x3f),(byte)(mobile&1));
    }
    public static void Dmx(IList<Fixture> fixtures,DigitalMusicFrame frame,
        MusicSettings settings,bool movement,string style="Festival",double response=1.0,long? visualBeats=null){
        if(frame.Quiet||frame.Energy<.045){
            foreach(var f in fixtures){
                f.Mode="Manuale";f.Intensity=0;f.White=0;f.Ring=0;
            }
            return;
        }
        style=Style(style);response=Math.Clamp(double.IsFinite(response)?response:1,.5,1.6);
        double seconds=frame.Seconds;
        double energy=Unit(frame.Energy*response);
        bool kick=frame.Kick>.45||frame.Impact||frame.Pulse>.65&&frame.Bass>.66;
        bool snare=frame.Snare>.45;
        double bass=Unit(frame.Bass),mid=Unit(frame.Mid),high=Unit(frame.High);
        long beats=Math.Max(0,visualBeats??frame.Beats);
        int scene=(int)(beats/8%100000);
        int phase=(int)(beats/Math.Clamp(settings.DigitalColorBeats,1,16)%6);
        // Coherent palettes, but fixture-specific colors and non-uniform dimmers.
        string[] palette=style switch{
            "Breakbeat"=>["#FF743D","#47B6FF","#FA80CB","#FDDA55","#854BFC","#22DEB7"],
            "Trance"=>["#4D75F7","#A277FF","#E1A3F4","#34D8F8","#77E6CD","#F8B5EA"],
            "Techno"=>["#00D9FF","#7828FF","#F76DB9","#14F4C9","#294DCB","#D9F9FF"],
            "Melodico"=>["#F353C5","#6A4EFF","#FFBD60","#62DAF4","#A4B5FF","#FF86B5"],
            "Minimal"=>["#F7F9FF","#8E94FF","#14B7D1","#DAD8FE","#344987","#C9DEFA"],
            "Atmosfera"=>["#294CAA","#765BBF","#146D90","#B49BE5","#32557A","#8D8FCD"],
            "NEXUS classico"=>["#8A4CFF","#18CCEB","#FC5687","#E4A1FF","#166BA8","#9168CD"],
            _=>["#8E31E8","#13CED8","#FFBB58","#F95B8F","#36B5F8","#EABE73"]};
        var par=fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0)
            .OrderBy(f=>f.Id).ToArray();
        int lead=par.Length==0?0:(int)((beats/2+scene)%par.Length);
        int answer=par.Length==0?0:(lead+Math.Max(1,par.Length/2))%par.Length;
        int movingIndex=0;
        // Accents are local to the instrument that leads; a bass hit does not
        // turn every fixture on at full intensity. Continuous energy supplies
        // the underlying look, drum transients add short isolated accents.
        double accent=Math.Clamp(Math.Max(frame.Kick,frame.Snare*.75)*.26+
            frame.Pulse*.12+frame.Hat*.06,0,.42);
        foreach(var f in fixtures){
            if(f.Role==FixtureRole.Disabled||f.MusicGain<=0){
                f.Intensity=0;f.White=0;f.Ring=0;continue;
            }
            int bank=RigGroups.Phase(f);
            int max=(int)Math.Round(Math.Clamp(settings.Intensity,0,100)*Math.Clamp(f.MusicGain,0,100)/100.0);
            int i=Array.IndexOf(par,f);
            double role=i<0?.52:i==lead?1:i==answer?.66:
                .17+.14*(.5+.5*Math.Sin(seconds*.9+i));
            double envelope;
            switch(style){
                case "Techno": envelope=.12+.62*bass+(kick?.26:0)+(snare?.15:0);
                    role=i<0?.55:i==lead?1:i==answer?.26:.07;break;
                case "Breakbeat": envelope=.10+.36*energy+.24*bass+.12*high+
                    (kick?.20:0)+(snare?.16:0);
                    role=i<0?.45:i==lead?1:i==answer?.75:.08;break;
                case "Trance": envelope=.20+.38*energy+.26*mid+.12*high;
                    role=i<0?.65:i==lead?1:i==answer?.83:.22;break;
                case "Melodico": envelope=.20+.43*energy+.26*mid+(snare?.09:0);
                    role=i<0?.55:i==lead?1:i==answer?.72:.25;break;
                case "Minimal": envelope=.08+.49*energy+(kick?.32:0);
                    role=i<0?.45:i==lead?1:i==answer?.21:.045;break;
                case "Atmosfera": envelope=.14+.46*energy+.14*mid;
                    role=i<0?.65:i==lead?.83:i==answer?.70:.33;break;
                case "NEXUS classico": envelope=.10+.76*energy+.10*(bank==0?bass:mid);break;
                default: envelope=.11+.53*energy+.18*bass+(kick?.19:0)+(snare?.07:0);
                    if(frame.Impact&&i>=0)role=Math.Max(role,i==lead?1:.48);
                    break;
            }
            double localAccent=(i==lead?accent:i==answer?accent*.44:
                i<0?frame.Kick*.075:frame.Hat*.045);
            // Low-energy passages retain contrast; busy drops alternate lead
            // and answer instead of saturating all fixtures identically.
            if(style=="Minimal"&&i>=0&&i!=lead&&!snare)localAccent=0;
            int level=(int)Math.Round(Math.Clamp(envelope+localAccent,0,1)*max*
                Math.Clamp(role,0,1));
            f.Mode="Manuale";f.Intensity=Math.Clamp(level,0,Math.Clamp(max,0,100));
            int side=(i>=0?i:movingIndex+1)%2;
            int colorIndex=(phase+(settings.PairedColors?side:bank+(i>=0?i:scene)))%palette.Length;
            string hue=settings.CustomPalette?(side==0?settings.ColorA:settings.ColorB):palette[colorIndex];
            f.Color=settings.DigitalWhiteHits&&kick&&i==lead&&(style is "Festival" or "Techno" or "Breakbeat")?"#FFFFFF":hue;
            f.White=0;f.Ring=0; // no unconfirmed ring, shutter or laser commands
            if(f.Moving){
                int head=movingIndex++;
                if(movement&&settings.MotionPreferred&&f.ShowMotionGain>0){
                    if(settings.MotionRange<=0)continue;
                    // Alternating head trajectories are independently slew limited;
                    // calibrated pan/tilt bounds and physical motion arm prevail.
                    double gain=Math.Clamp(f.ShowMotionGain/100.0,0,1);
                    double span=Math.Clamp(settings.MotionRange,0,30)*gain;
                    double speed=style switch{
                        "Techno"=>1.35,"Breakbeat"=>.96,"Trance"=>.78,
                        "Minimal"=>.70,"Atmosfera"=>.52,"Melodico"=>.81,_=>1.05};
                    // Multiplying absolute uptime by a changing bass level made the
                    // target jump randomly on every frame. Bass controls radius only.
                    double angle=seconds*speed*settings.MotionPace/100.0+head*Math.PI+f.Id*.11;
                    double drive=.50+.32*energy+.18*bass;
                    // Each style has a recognizable trajectory, without
                    // enabling movement or bypassing the calibrated limits.
                    double x=style switch{
                        "Breakbeat"=>Math.Sin(angle)*Math.Cos(angle*.37+head),
                        "Trance"=>Math.Sin(angle*.72+Math.Sin(angle*.19)),
                        "Atmosfera"=>Math.Sin(angle*.45),
                        "Techno"=>2/Math.PI*Math.Asin(Math.Sin(angle)),
                        "Festival"=>Math.Sin(angle+.45*Math.Sin(angle*.5)),
                        _=>Math.Sin(angle)};
                    double y=style switch{
                        "Breakbeat"=>Math.Cos(angle*.43+head*.7),
                        "Trance"=>Math.Sin(angle*.46+head*.6),
                        "Minimal"=>Math.Sin(angle*.32),
                        "Festival"=>Math.Sin(angle*2)*.88,
                        "Techno"=>Math.Cos(angle*.5),
                        _=>Math.Cos(angle*.71+head*.5)};
                    int pan=(int)Math.Round(f.ShowPanCenter+span*drive*x);
                    int tilt=(int)Math.Round(f.ShowTiltCenter+span*.73*drive*y);
                    int slew=settings.MotionVelocity==0?0:Math.Min(1+settings.MotionVelocity/35,style=="Atmosfera"?1:energy>.65?3:2);
                    f.Pan=(int)MotionBounds.Pan(f,Math.Clamp(f.Pan+Math.Clamp(pan-f.Pan,-slew,slew),0,100));
                    f.Tilt=(int)MotionBounds.Tilt(f,Math.Clamp(f.Tilt+Math.Clamp(tilt-f.Tilt,-slew,slew),0,100));
                }
            }
        }
    }
}
