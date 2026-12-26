namespace PulseLight.Core;

public enum MusicStyle { Adaptive, Club, Cinematic, Chill, Festival }
public enum MusicSection { Listening, Intro, Groove, Build, Drop, Break }
public enum EffectBalance { Adaptive, Ensemble, Spatial }
public enum ParSequenceOrder { AdaptivePhysical, Numbered, PhysicalGroups }
public enum MusicPattern { Wash, Breathe, PhysicalWave, Alternate, Chase, Mirror, Orbit, Halo }
public sealed class MusicSettings
{
    public MusicStyle Style{get;set;}=MusicStyle.Adaptive;
    public int Intensity{get;set;}=55;
    public LaserPreviewMode LaserStartMode{get;set;}=LaserPreviewMode.Music;
    public bool PairedColors{get;set;}=true;
    public int DirectorRevision{get;set;}
    public void UpgradeDirector(){
        if(DirectorRevision>=2)return;
        if(DirectorRevision==1&&DigitalBlendMs==100&&DigitalPace==85&&DigitalColorBeats==4&&
            DigitalChaseMix==70&&DigitalEspMinMs==170&&DigitalAccentThreshold==65&&
            DigitalAccentPauseMs==2000&&!DigitalWhiteHits){
            DigitalBlendMs=80;DigitalPace=95;DigitalEspMinMs=150;
        }
        if(DigitalBlendMs==190&&DigitalPace==55&&DigitalColorBeats==4&&DigitalChaseMix==45&&
            DigitalEspMinMs==260&&DigitalAccentThreshold==72&&DigitalAccentPauseMs==2600&&!DigitalWhiteHits){
            DigitalBlendMs=80;DigitalPace=95;DigitalChaseMix=70;
            DigitalEspMinMs=150;DigitalAccentThreshold=65;DigitalAccentPauseMs=2000;
        }
        DirectorRevision=2;
    }
    public int DigitalBlendMs{get;set;}=80;
    public int DigitalPace{get;set;}=95;
    public int DigitalColorBeats{get;set;}=4;
    public int DigitalChaseMix{get;set;}=70;
    public int DigitalEspMinMs{get;set;}=150;
    public int DigitalAccentPauseMs{get;set;}=2000;
    public int DigitalAccentThreshold{get;set;}=65;
    public bool DigitalWhiteHits{get;set;}=false;
    public bool PauseAtmosphere{get;set;}=true;
    public bool DigitalShutter{get;set;}=true;
    public bool AllParsOnDrop{get;set;}=true;
    public bool AllParsOnBeat{get;set;}=false;
    public int PulseFlashMix{get;set;}=85;
    public int SyncOffsetMs{get;set;}=0;
    public int MotionRange{get;set;}=10;
    public TransitionMode Transition{get;set;}=TransitionMode.HoldLast;
    public int TransitionLevel{get;set;}=35;
    public int TransitionMs{get;set;}=450;
    public string TransitionScene{get;set;}="";
    public int FadePercent{get;set;}=50;
    public bool AdaptivePhraseFade{get;set;}=false;
    public bool BeatColorRelay{get;set;}=true;
    public bool ParRibbonAuto{get;set;}=true;
    public int MotionPace{get;set;}=150;
    public bool MotionPreferred{get;set;}=true;
    public Preset LivePreset{get;set;}=Preset.GroupWave;
    public int LiveBpm{get;set;}=90;
    public int LiveLevel{get;set;}=45;
    public bool LiveParallel{get;set;}=true;
    public bool LiveCustom{get;set;}
    public string LiveColorA{get;set;}="#FF4000";
    public string LiveColorB{get;set;}="#7040FF";
    public bool LiveMotionPreferred{get;set;}
    public int LiveScope{get;set;}
    public string LiveGroup{get;set;}="";
    public bool MirrorMotion{get;set;}=true;
    public bool SpatialDirector{get;set;}=true;
    public bool NativeWhite{get;set;}=true;
    public int SpatialContrast{get;set;}=90;
    public int PreparationDepth{get;set;}=4;
    public bool AutomaticQueueDownloads{get;set;}=true;
    public bool CinematicLayers{get;set;}=true;
    public ParSequenceOrder ParOrder{get;set;}=ParSequenceOrder.Numbered;
    public bool IndependentHeadPalette{get;set;}=true;
    public ColorTheme Theme{get;set;}=ColorTheme.Adaptive;
    public int ThemePhrases{get;set;}=2;
    public bool ThemePars{get;set;}
    public bool StageHarmony{get;set;}=true;
    public bool DropColorLayouts{get;set;}=true;
    public EffectBalance EffectBalance{get;set;}=PulseLight.Core.EffectBalance.Adaptive;
    public int[] PreferredSelection{get;set;}=[1];
    public Dictionary<string,SongDirection> SongDirections{get;set;}=new();
    public SongDirection DirectionFor(string id)=>SongDirections.GetValueOrDefault(id,SongDirection.Auto);
    public PulseMotif? PulseOverride{get;set;}
    public bool PulseChases{get;set;}=true;
    public bool PulseRhythmStrobe{get;set;}=true;
    public bool StrobePreferred{get;set;}=true;
    public bool StrobeHeadsConfirmed{get;set;}
    public bool AdaptiveStrobeColor{get;set;}=true;
    public double ManualStrobeSeconds{get;set;}=1;
    public bool AccentPreferred{get;set;}
    public int AccentStrength{get;set;}=40;
    public bool AccentPre{get;set;}=true;
    public bool AccentImpact{get;set;}=true;
    public bool AccentPhrase{get;set;}=true;
    public bool AccentRelease{get;set;}=true;
    public AccentColor AccentColor{get;set;}=PulseLight.Core.AccentColor.White;
    public AccentTarget AccentTarget{get;set;}=PulseLight.Core.AccentTarget.Spatial;
    public bool PulsePreferred{get;set;}
    public int PulseStrength{get;set;}=50;
    public PulseTarget PulseTarget{get;set;}=PulseLight.Core.PulseTarget.AllLed;
    public int MotionVelocity{get;set;}=65;
    public int StrobeLevel{get;set;}=50;
    public int StrobeHeadSpeed{get;set;} // 0 inherits the chosen cue's CH5
    public int StrobeSpeed{get;set;}=32;
    public StrobeTarget StrobeTarget{get;set;}=PulseLight.Core.StrobeTarget.Spatial;
    public bool ArtisticHybrid{get;set;}=true;
    public StrobeColor StrobeColor{get;set;}=PulseLight.Core.StrobeColor.Scene;
    public string StrobeGroup{get;set;}="";
    public bool StrobeSuspense{get;set;}=true;
    public bool StrobeImpact{get;set;}=true;
    public bool StrobePhrase{get;set;}=true;
    public bool StrobeExtendedDrops{get;set;}=false;
    public bool StrobeDropBursts{get;set;}=true;
    // 2.2.4: CH5 usato nei drop (Impact/burst) e, in parte, nella rampa della costruzione. Il valore "normale" resta StrobeSpeed.
    public int StrobeDropSpeed{get;set;}=190;
    public bool StrobeBuildRamp{get;set;}=true;
    // 2.2.4: velocita' degli effetti automatici (moltiplicatore del clock a battiti). 100 = come prima, 200 = doppia.
    public int EffectPace{get;set;}=200;
    public bool CustomPalette{get;set;}
    public string ColorA{get;set;}="#8B5CF6";
    public string ColorB{get;set;}="#00B8E0";
    public bool Rings{get;set;}
    public bool FollowGroups{get;set;}=true;
    public int PhraseBeats{get;set;}=16;
    public MusicPattern Groove{get;set;}=MusicPattern.PhysicalWave;
    public MusicPattern Drop{get;set;}=MusicPattern.Alternate;
    public MusicPattern Break{get;set;}=MusicPattern.Breathe;
    public bool AutoPatterns{get;set;}=true;
    public string GrooveScene{get;set;}="";
    public string DropScene{get;set;}="";
    public string BreakScene{get;set;}="";
    public string IntroScene{get;set;}="";
    public string BuildScene{get;set;}="";
    public string SceneFor(MusicSection phase)=>phase switch{MusicSection.Groove=>GrooveScene,MusicSection.Drop=>DropScene,MusicSection.Break=>BreakScene,MusicSection.Build=>BuildScene,_=>IntroScene};
    public MusicSettings Copy(){
        var copy=(MusicSettings)MemberwiseClone();
        copy.SongDirections=new(SongDirections);
        return copy;
    }
    public bool IsValid()=>SongDirections!=null&&SongDirections.Values.All(v=>Enum.IsDefined(v))&&Enum.IsDefined(LaserStartMode)&&DigitalBlendMs is >=0 and <=600&&
        DigitalPace is >=25 and <=100&&DigitalColorBeats is >=1 and <=16&&DigitalChaseMix is >=0 and <=100&&
        DigitalEspMinMs is >=100 and <=1000&&DigitalAccentPauseMs is >=750 and <=8000&&
        DigitalAccentThreshold is >=36 and <=100&&PulseFlashMix is >=0 and <=100&&Enum.IsDefined(Theme)&&ThemePhrases is >=1 and <=4&&Enum.IsDefined(EffectBalance)&&Enum.IsDefined(ParOrder)&&PreparationDepth is >=0 and <=32&&PreferredSelection is {Length:>0}&&PreferredSelection.All(id=>id is >=1 and <=7)&&PreferredSelection.Distinct().Count()==PreferredSelection.Length&&Enum.IsDefined(LivePreset)&&LiveBpm is >=30 and <=180&&LiveLevel is >=0 and <=100&&LiveScope is >=0 and <=7&&LiveGroup!=null&&EffectFavorite.ValidColor(LiveColorA)&&EffectFavorite.ValidColor(LiveColorB)&&SpatialContrast is >=0 and <=100&&AccentStrength is >=0 and <=100&&PulseStrength is >=0 and <=100&&ManualStrobeSeconds is .5 or 1 or 2 or 4&&Enum.IsDefined(AccentColor)&&Enum.IsDefined(AccentTarget)&&Enum.IsDefined(PulseTarget)&&Enum.IsDefined(Style)&&Enum.IsDefined(Transition)&&TransitionLevel is >=0 and <=100&&TransitionMs is >=0 and <=2000&&FadePercent is >=0 and <=100&&MotionPace is >=50 and <=200&&MotionVelocity is >=0 and <=100&&StrobeLevel is >=0 and <=100&&StrobeHeadSpeed is >=0 and <=255&&StrobeSpeed is >=1 and <=255&&StrobeDropSpeed is >=1 and <=255&&EffectPace is >=50 and <=300&&Enum.IsDefined(StrobeTarget)&&Enum.IsDefined(StrobeColor)&&StrobeGroup!=null&&Intensity is >=0 and <=100&&SyncOffsetMs is >=-250 and <=250&&MotionRange is >=0 and <=20&&PhraseBeats is 8 or 16 or 32&&EffectFavorite.ValidColor(ColorA)&&EffectFavorite.ValidColor(ColorB)&&Enum.IsDefined(Groove)&&Enum.IsDefined(Drop)&&Enum.IsDefined(Break);
}

// Real-time heuristic director. Section labels are estimates, not source-separated stems or ML.
public sealed class MusicDirector
{
    readonly Queue<double> intervals=new();
    double start=-1,last=-1,beatAt=-100,period=.5,slow=.025,fast=.025,prevBass,prevRms,fluxMean=.004,quietTime,sectionAt=-1;
    double bass,mid,high,energy,confidence;
    double lastRender=-1;
    int beats;
    MusicSection section=MusicSection.Listening;
    MusicSection candidate=MusicSection.Listening;
    double candidateAt;
    public double Bpm=>intervals.Count>=3?60/period:0;
    public double Confidence=>confidence;
    public int Beats=>beats;
    public double Bass=>bass; public double Mid=>mid; public double High=>high;public double Energy=>energy;
    public MusicSection Section=>section;
    public MusicPattern Pattern{get;private set;}=MusicPattern.Wash;
    public bool Ready=>last>=0;
    public void Reset(){start=last=sectionAt=lastRender=-1;beatAt=-100;period=.5;slow=fast=.025;prevBass=prevRms=0;fluxMean=.004;quietTime=0;bass=mid=high=energy=confidence=0;beats=0;section=candidate=MusicSection.Listening;candidateAt=0;intervals.Clear();Pattern=MusicPattern.Wash;}
    public void Observe(MusicFeature f){
        if(!double.IsFinite(f.Time)||!double.IsFinite(f.Rms)||!double.IsFinite(f.Bass)||!double.IsFinite(f.Mid)||!double.IsFinite(f.High)||!double.IsFinite(f.Flux))return;
        if(last>=0&&f.Time<=last)return;
        if(last>=0&&f.Time-last>1.2)Reset();
        if(start<0){start=f.Time;sectionAt=f.Time;}
        double dt=last<0? .043:Math.Clamp(f.Time-last,.005,.2);last=f.Time;
        energy=Math.Clamp(f.Rms,0,1);bass=Math.Clamp(f.Bass,0,1);mid=Math.Clamp(f.Mid,0,1);high=Math.Clamp(f.High,0,1);
        double mix=.60*energy+.40*bass;
        double alpha(double tau)=>1-Math.Exp(-dt/tau);
        slow+=(mix-slow)*alpha(8);fast+=(mix-fast)*alpha(.65);fluxMean+=(f.Flux-fluxMean)*alpha(2);
        quietTime=energy<.009?quietTime+dt:0;
        double rise=bass-prevBass,rmsRise=energy-prevRms;prevBass=bass;prevRms=energy;
        bool onset=energy>.014&&(rise>Math.Max(.007,slow*.16)||rmsRise>.025&&f.Flux>Math.Max(.005,fluxMean*1.35))&&f.Time-beatAt>.25;
        if(onset){double gap=f.Time-beatAt;
            if(gap>=.28&&gap<=1.5){while(gap> .86)gap/=2;while(gap<.33)gap*=2;
                if(intervals.Count>=3){if(Math.Abs(gap*2-period)<Math.Abs(gap-period)&&gap*2<=.86)gap*=2;if(Math.Abs(gap/2-period)<Math.Abs(gap-period)&&gap/2>=.33)gap/=2;}
                intervals.Enqueue(gap);if(intervals.Count>12)intervals.Dequeue();var sorted=intervals.OrderBy(x=>x).ToArray();double median=sorted[sorted.Length/2];period=intervals.Count<3?median:period*.7+median*.3;
                confidence=Math.Clamp(intervals.Count/8.0*(1-sorted.Average(x=>Math.Abs(x-period))/Math.Max(.10,period)*3),0,1);}
            beatAt=f.Time;beats++;
        }
        if(f.Time-beatAt>period*4)confidence*=Math.Exp(-dt/2);
        MusicSection target;
        if(quietTime>.65)target=MusicSection.Break;
        else if(f.Time-start<2.5)target=MusicSection.Listening;
        else if(fast<Math.Max(.014,slow*.47))target=MusicSection.Break;
        else if(section==MusicSection.Break&&fast>Math.Max(.025,slow*1.12)||section==MusicSection.Build&&fast>Math.Max(.03,slow*1.4))target=MusicSection.Drop;
        else if(section==MusicSection.Drop&&f.Time-sectionAt<Math.Clamp(period*8,2,7))target=MusicSection.Drop;
        else if(fast>Math.Max(.025,slow*1.65)&&f.Time-start>5)target=MusicSection.Drop;
        else if(fast>Math.Max(.017,slow*1.16)&&f.Time-start>4)target=MusicSection.Build;
        else if(f.Time-start<6)target=MusicSection.Intro;
        else target=MusicSection.Groove;
        if(target!=candidate){candidate=target;candidateAt=f.Time;}
        double hold=target==MusicSection.Drop? .20:target==MusicSection.Break? .30:target==MusicSection.Listening?0:1.0;
        if(candidate!=section&&f.Time-candidateAt>=hold){section=candidate;sectionAt=f.Time;}
    }
    static string Mix(string a,string b,double t){int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int C(int shift)=>(int)Math.Round(((x>>shift)&255)*(1-t)+((y>>shift)&255)*t);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    static double Wave(double phase)=>.5+.5*Math.Cos(Math.Tau*phase);
    static readonly string[][] palettes=[ ["#155FCE","#8651D8"],["#008EAD","#C050D0"],["#FA7020","#6545E0"],["#2875C9","#EC527D"] ];
    public void Apply(IList<Fixture> fixtures,double t,MusicSettings cfg,bool motion,bool alternate,bool mirrorTilt,MusicSection? plan=null,IReadOnlyList<Scene>? scenes=null){
        if(!Ready||!cfg.IsValid()||!double.IsFinite(t))return;
        double dt=lastRender<0? .085:Math.Clamp(t-lastRender,.01,.25);lastRender=t;
        double phase=beatAt<0?0:Math.Clamp((t-beatAt)/period,0,4);double grid=(Math.Max(0,beats-1)+phase)*ShowPace.Factor(cfg);
        int phrase=Math.Max(0,(int)(grid/cfg.PhraseBeats));
        double pulse=Math.Exp(-Math.Max(0,phase%1)*3.0)*confidence;
        bool silent=quietTime>.65;
        // Offline structure can guide scene changes, but never overrides silence or live warm-up.
        MusicSection effective=section;if(!silent&&section!=MusicSection.Listening&&plan is MusicSection hint){if(hint==MusicSection.Drop&&energy>.012)effective=MusicSection.Drop;else if(hint==MusicSection.Build&&section!=MusicSection.Drop)effective=MusicSection.Build;else if(hint==MusicSection.Break&&energy<.025)effective=MusicSection.Break;}
        bool low=effective is MusicSection.Break or MusicSection.Intro or MusicSection.Listening;
        Pattern=effective switch{MusicSection.Break=>cfg.Break,MusicSection.Listening or MusicSection.Intro=>MusicPattern.Wash,MusicSection.Build=>MusicPattern.Chase,MusicSection.Drop=>cfg.Drop,_=>cfg.Groove};
        if(cfg.AutoPatterns){if(effective==MusicSection.Groove)Pattern=(phrase%4) switch{0=>cfg.Groove,1=>MusicPattern.Chase,2=>MusicPattern.Alternate,_=>MusicPattern.Mirror};if(effective==MusicSection.Drop&&phrase%2==1)Pattern=MusicPattern.Alternate;}
        if(cfg.Style==MusicStyle.Chill&&effective!=MusicSection.Break)Pattern=phrase%2==0?MusicPattern.Breathe:MusicPattern.Wash;
        if(cfg.Style==MusicStyle.Cinematic&&effective==MusicSection.Groove)Pattern=phrase%2==0?MusicPattern.Orbit:MusicPattern.Wash;
        if(cfg.Style==MusicStyle.Club&&effective==MusicSection.Groove&&cfg.AutoPatterns)Pattern=phrase%2==0?MusicPattern.Alternate:MusicPattern.PhysicalWave;
        bool useAlt=Pattern==MusicPattern.Alternate||(cfg.FollowGroups&&alternate&&Pattern!=MusicPattern.PhysicalWave);
        var palette=cfg.CustomPalette?new[]{cfg.ColorA,cfg.ColorB}:palettes[phrase%palettes.Length];
        double intensity=cfg.Intensity*(cfg.Style==MusicStyle.Chill? .65:1);double baseLevel=effective switch{MusicSection.Listening=>.18,MusicSection.Intro=>.28,MusicSection.Break=>.15,MusicSection.Build=>.55,MusicSection.Drop=>.82,_=>.63};
        var sceneId=cfg.SceneFor(effective);var scene=string.IsNullOrEmpty(sceneId)?null:scenes?.FirstOrDefault(s=>s.Id==sceneId);
        var ordered=fixtures.OrderBy(f=>f.Id).ToArray();
        for(int i=0;i<ordered.Length;i++){var f=ordered[i];int g=RigGroups.Phase(f,useAlt);double sign=g==0?1:-1;double wave=Wave(grid/4+g*.5);
            double shape=Pattern switch{MusicPattern.Breathe=>.45+.55*Wave(grid/8),MusicPattern.Alternate or MusicPattern.PhysicalWave=>.30+.70*wave,MusicPattern.Chase=>.25+.75*Wave(grid/4-i/(double)Math.Max(1,ordered.Length)),MusicPattern.Mirror or MusicPattern.Orbit=>.65+.35*wave,MusicPattern.Halo=>.45+.35*wave,_=>.8};
            // Continuous accents only; no rapid on/off, no shutter or laser.
            double accent=low?0:Math.Min(.15,.10*pulse+Math.Clamp(bass*1.4+mid*.2,0,.10));
            var sceneFixture=scene?.States.FirstOrDefault(x=>x.Id==f.Id);double sceneLevel=sceneFixture==null?1:Math.Clamp(sceneFixture.Intensity,0,100)/100.0;
            int target=silent?0:(int)Math.Round(intensity*sceneLevel*Math.Clamp(baseLevel*shape+accent,0,1));
            double blend=1-Math.Exp(-dt/.10);int delta=target-f.Intensity;int step=(int)Math.Round(delta*blend);if(step==0&&delta!=0)step=Math.Sign(delta);
            f.Intensity=Math.Clamp(f.Intensity+Math.Clamp(step,-20,20),0,cfg.Intensity);
            double colorMix=Pattern is MusicPattern.Alternate or MusicPattern.PhysicalWave?g:Pattern==MusicPattern.Chase?Wave(grid/16+i/(double)Math.Max(1,ordered.Length)):Wave(grid/32+g*.5);
            string targetColor=sceneFixture!=null&&EffectFavorite.ValidColor(sceneFixture.Color)?sceneFixture.Color:Mix(palette[0],palette[1],colorMix);
            f.SetColor(Mix(f.Color,targetColor,1-Math.Exp(-dt/.16)));
            if(f.Moving){f.Ring=cfg.Rings&&!low&&!silent&&cfg.Intensity>0&&Pattern==MusicPattern.Halo?30:0;f.RingSpeed=45;
                if(motion&&cfg.MotionRange>0&&!silent&&!low&&(Pattern is MusicPattern.Mirror or MusicPattern.Orbit or MusicPattern.Alternate or MusicPattern.Chase)){
                    double angle=grid*Math.Tau/32;int pan=(int)Math.Round(50+sign*cfg.MotionRange*Math.Sin(angle));int tilt=(int)Math.Round(50+(mirrorTilt?sign:1)*cfg.MotionRange*.6*Math.Cos(angle));
                    f.Pan+=Math.Clamp(pan-f.Pan,-1,1);f.Tilt+=Math.Clamp(tilt-f.Tilt,-1,1);f.MoveSpeed=200;
                }
            }
        }
    }
}
