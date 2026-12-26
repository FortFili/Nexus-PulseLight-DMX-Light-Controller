namespace PulseLight.Core;

// A frozen per-fixture timeline: one frame every 50 ms, independently of audio/CPU jitter.
public readonly record struct LightKeyframe(byte R,byte G,byte B,byte Level,byte Pan,byte Tilt,byte Ring,byte RingSpeed,byte Speed,byte White=0);
public sealed class ConcertPlayback
{
    public const double StepSeconds=.05;
    public int[] FixtureIds{get;}
    public int FrameCount{get;}
    public double Duration{get;}
    public AccentTrack Accents{get;}
    public BeatPulseTrack Pulses{get;}
    public PulseSequence Sequence {get;private init;}=null!;
    public StrobeTrack Strobes{get;}
    public StrobeTrack ExtendedStrobes{get;}
    public StrobeTrack BurstStrobes{get;}
    // Priorita: drop estesi (scelta esplicita dell'utente) > drop intensi a burst > partitura normale.
    public StrobeTrack StrobesFor(bool extended,bool bursts=false,StrobeTarget target=StrobeTarget.Spatial)=>target==StrobeTarget.Hybrid&&bursts?BurstStrobes:extended?ExtendedStrobes:bursts?BurstStrobes:Strobes;
    public IReadOnlyList<DriveProfile> DriveProfiles{get;}
    public IReadOnlyList<ThemeCue> Themes{get;}
    public IReadOnlyList<StageCue> StageCues{get;}
    readonly bool sharedTheme;
    readonly LightKeyframe[] frames;
    readonly byte[] laser;
    readonly bool preserveDark;
    ConcertPlayback(int[] ids,int count,double duration,LightKeyframe[] frames,AccentTrack accents,BeatPulseTrack pulses,StrobeTrack strobes,StrobeTrack extendedStrobes,StrobeTrack burstStrobes,byte[] laser,bool preserveDark,IReadOnlyList<DriveProfile> driveProfiles,IReadOnlyList<ThemeCue> themes,IReadOnlyList<StageCue> stageCues,bool sharedTheme){StageCues=stageCues;this.sharedTheme=sharedTheme;DriveProfiles=driveProfiles;Themes=themes;FixtureIds=ids;FrameCount=count;Duration=duration;this.frames=frames;Accents=accents;Pulses=pulses;Strobes=strobes;ExtendedStrobes=extendedStrobes;BurstStrobes=burstStrobes;this.laser=laser;this.preserveDark=preserveDark;}
    // Livello laser 0..1 della testa nella scena compilata (stessi look e stesse dissolvenze della luce), interpolato come i keyframe.
    public double LaserAt(double time,int fixtureId){int j=Array.IndexOf(FixtureIds,fixtureId);if(j<0)return 0;double position=Math.Clamp(double.IsFinite(time)?time/StepSeconds:0,0,FrameCount-1);int frame=(int)Math.Floor(position);double blend=position-frame;double a=laser[Math.Clamp(frame,0,FrameCount-1)*FixtureIds.Length+j],b=laser[Math.Clamp(frame+1,0,FrameCount-1)*FixtureIds.Length+j];return(a+(b-a)*blend)/255.0;}
    public LightKeyframe At(int frame,int index)=>frames[Math.Clamp(frame,0,FrameCount-1)*FixtureIds.Length+index];
    public static ConcertPlayback Compile(ConcertScore score,Show rig,CancellationToken ct=default,EditorialScore? editorial=null,MusicalCharacter? character=null){
        var fixtures=rig.Fixtures.OrderBy(f=>f.Id).Select(f=>f.Copy()).ToList();var ids=fixtures.Select(f=>f.Id).ToArray();int count=(int)Math.Ceiling(score.Duration/StepSeconds)+1;
        var driveProfiles=MusicDrive.Analyze(score,ct);var burstTrack=StrobeTrack.ComposeBursts(score,rig.Music.StrobeBuildRamp);
        var data=new LightKeyframe[count*ids.Length];var laser=new byte[count*ids.Length];var laserLevels=new double[ids.Length];var cfg=rig.Music.Copy();cfg.Intensity=100;var orderedPars=fixtures.Where(f=>!f.Moving).ToArray();
        var dropNumbers=new int[score.Cues.Count];int dropNumber=-1;
        foreach(var cue in score.Cues){if(cue.Section==MusicSection.Drop&&(cue.Phrase==0||score.Cues[cue.Phrase-1].Section!=MusicSection.Drop))dropNumber++;dropNumbers[cue.Phrase]=Math.Max(0,dropNumber);}
        var layoutPars=CinematicLayers.OrderPars(orderedPars,cfg.ParOrder);
        var themes=ColorThemes.Compose(score,cfg,driveProfiles);var stageCues=StageComposition.Compose(score,cfg,driveProfiles,themes);var orderedHeads=fixtures.Where(f=>f.Moving).ToArray();
        {
            foreach(var f in fixtures){f.Pan=f.ShowPanCenter;f.Tilt=f.ShowTiltCenter;f.Intensity=0;}
            var levels=new double[ids.Length];var red=new double[ids.Length];var green=new double[ids.Length];var blue=new double[ids.Length];var white=new double[ids.Length];var priorPan=new int[ids.Length];var priorTilt=new int[ids.Length];
            for(int i=0;i<count;i++){if((i&127)==0)ct.ThrowIfCancellationRequested();double pos=Math.Min(score.Duration-.001,i*StepSeconds);for(int j=0;j<ids.Length;j++){priorPan[j]=fixtures[j].Pan;priorTilt[j]=fixtures[j].Tilt;}score.Render(fixtures,pos,cfg,true,rig.UseAlternateGroups,rig.MirrorTilt,rig.Scenes,orderedPars);
                var profile=driveProfiles[score.CueAt(pos).Phrase];
                SpatialDirector.Render(score,fixtures,pos,cfg,rig.MirrorTilt,priorPan,priorTilt,editorial?.At(pos),profile);
                if(cfg.CinematicLayers&&cfg.SpatialDirector)CinematicLayers.Render(score,fixtures,pos,cfg,editorial?.At(pos),profile);
                CinematicLayers.RenderHeadPalette(score,fixtures,pos,cfg,profile);
                var currentCue=score.CueAt(pos);var themeCue=themes[currentCue.Phrase];var theme=themeCue.Theme;
                if(cfg.IndependentHeadPalette&&theme!=ColorTheme.Legacy){
                    for(int headIndex=0;headIndex<orderedHeads.Length;headIndex++)ColorThemes.Apply(orderedHeads[headIndex],theme,headIndex+(themeCue.WhiteFirst?1:0),cfg.NativeWhite);
                }
                if(cfg.ThemePars&&!cfg.CustomPalette&&theme!=ColorTheme.Legacy){
                    for(int parIndex=0;parIndex<orderedPars.Length;parIndex++)if(CinematicLayers.Owns(orderedPars[parIndex],cfg,currentCue.Section))ColorThemes.Apply(orderedPars[parIndex],theme,parIndex,false);
                }
                StageComposition.Render(stageCues[currentCue.Phrase],currentCue,themeCue,fixtures,pos,cfg);
                bool drop=currentCue.Section==MusicSection.Drop;
                if(drop)DropColorPlan.Render(currentCue,themeCue,profile,layoutPars,orderedHeads,cfg,currentCue.Phrase-score.SectionSpan(currentCue.Phrase).First,dropNumbers[currentCue.Phrase]);
                if(cfg.SpatialDirector&&fixtures.All(f=>f.Intensity<=0||(f.Color.Equals("#000000",StringComparison.OrdinalIgnoreCase)&&f.White==0))&&score.SampleAt(pos).Energy>.045){
                    var wash=fixtures.Where(f=>f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&string.IsNullOrEmpty(cfg.SceneFor(score.CueAt(pos).Section))).OrderBy(f=>f.Moving).ThenBy(f=>f.Id).FirstOrDefault();
                    if(wash!=null){
                        wash.SetColor("#F4BA7A");wash.Intensity=Math.Min(12,wash.MusicGain);
                        if(wash.Moving&&cfg.IndependentHeadPalette)ColorThemes.Apply(wash,theme,Array.IndexOf(orderedHeads,wash)+(themeCue.WhiteFirst?1:0),cfg.NativeWhite);
                        else if(!wash.Moving&&cfg.ThemePars&&!cfg.CustomPalette&&CinematicLayers.Owns(wash,cfg,currentCue.Section))ColorThemes.Apply(wash,theme,Array.IndexOf(orderedPars,wash),false);
                        if(StageComposition.Active(cfg)&&cfg.IndependentHeadPalette&&(wash.Moving||!cfg.CustomPalette))ColorThemes.Apply(wash,theme,RigGroups.Phase(wash)+(themeCue.WhiteFirst?1:0),cfg.NativeWhite);
                    }
                }
                bool festival=drop&&cfg.Style==MusicStyle.Festival;
                double smoothing=Math.Clamp(cfg.FadePercent/100.0,0,1);
                double fade=Math.Pow(festival?.65:drop?.55:.24,.5+smoothing),colorFade=Math.Pow(festival?.82:drop?.65:.28,.5+smoothing);
                var laserCue=score.CueAt(pos);var laserSample=score.SampleAt(pos);double laserBeat=score.BeatPosition(pos);double laserBeatFrac=laserBeat-Math.Floor(laserBeat);
                bool laserNextDrop=laserCue.Phrase+1<score.Cues.Count&&score.Cues[laserCue.Phrase+1].Section==MusicSection.Drop;
                bool laserStrobe=burstTrack.At(pos) is StrobeCue laserShutter&&(laserShutter.Kind==StrobeKind.DropBurst||laserShutter.Kind==StrobeKind.Impact);
                for(int j=0;j<ids.Length;j++){
                    var f=fixtures[j];int rgb=Convert.ToInt32(f.Color[1..],16);double l=f.Intensity;
                    // Fade targets with attack/release smoothing; no alternating zero/full frames.
                    levels[j]+=(l-levels[j])*fade;if(l==0&&levels[j]<.5)levels[j]=0;red[j]+=(((rgb>>16)&255)-red[j])*colorFade;green[j]+=(((rgb>>8)&255)-green[j])*colorFade;blue[j]+=((rgb&255)-blue[j])*colorFade;
                    white[j]+=(f.White-white[j])*colorFade;
                    if(i==0){red[j]=(rgb>>16)&255;green[j]=(rgb>>8)&255;blue[j]=rgb&255;white[j]=f.White;}
                    byte Byte(double x)=>(byte)Math.Clamp((int)Math.Round(x),0,255);
                    data[i*ids.Length+j]=new(Byte(red[j]),Byte(green[j]),Byte(blue[j]),Byte(levels[j]),Byte(f.Pan),Byte(f.Tilt),Byte(f.Ring),Byte(f.RingSpeed),Byte(f.MoveSpeed),Byte(white[j]));
                    // Laser delle teste: segue il look della scena e la stessa dissolvenza (attacco/rilascio) del dimmer.
                    laserLevels[j]+=((f.Moving&&f.Role!=FixtureRole.Disabled?LaserScene.Target(laserCue,l/100.0,laserSample,laserBeatFrac,pos-laserCue.Start,laserCue.End-pos,laserNextDrop,laserStrobe,Array.IndexOf(orderedHeads,f)):0)-laserLevels[j])*fade;
                    laser[i*ids.Length+j]=Byte(laserLevels[j]*255);
                }
            }
        }
        return new(ids,count,score.Duration,data,AccentTrack.Compose(score),BeatPulseTrack.Compose(score),StrobeTrack.Compose(score),StrobeTrack.ComposeExtended(score),burstTrack,laser,cfg.CinematicLayers&&cfg.SpatialDirector,driveProfiles,themes,stageCues,StageComposition.Active(cfg)&&cfg.IndependentHeadPalette&&!cfg.CustomPalette) {Sequence=PulseSequence.Compose(score,burstTrack,cfg.EffectPace,cfg.Style,character)};
    }
    public void Apply(IList<Fixture> fixtures,double time,int intensity,bool move,AccentOptions options=default,BeatPulseOptions pulseOptions=default,int motionStep=1){
        motionStep=Math.Clamp(motionStep,1,2);
        double position=Math.Clamp(double.IsFinite(time)?time/StepSeconds:0,0,FrameCount-1);int frame=(int)Math.Floor(position);double blend=position-frame;
        byte Lerp(byte a,byte b)=>(byte)Math.Round(a+(b-a)*blend);
        double factor=Math.Clamp(intensity,0,100)/100.0;
        foreach(var f in fixtures){int j=Array.IndexOf(FixtureIds,f.Id);if(j<0)continue;var a=At(frame,j);var b=At(frame+1,j);var k=new LightKeyframe(Lerp(a.R,b.R),Lerp(a.G,b.G),Lerp(a.B,b.B),Lerp(a.Level,b.Level),Lerp(a.Pan,b.Pan),Lerp(a.Tilt,b.Tilt),a.Ring,a.RingSpeed,a.Speed,Lerp(a.White,b.White));f.SetColor($"#{k.R:X2}{k.G:X2}{k.B:X2}");f.Mode="Manuale";f.Intensity=f.Role==FixtureRole.Disabled?0:Math.Min((int)Math.Round(k.Level*factor),(int)Math.Round(Math.Clamp(f.MusicGain,0,100)*factor));f.White=f.Moving&&f.Intensity>0?k.White:0;
            if(f.Moving){f.Ring=f.Intensity>0?k.Ring:0;f.RingSpeed=k.RingSpeed;if(move&&f.Role!=FixtureRole.Disabled){f.Pan+=Math.Clamp(k.Pan-f.Pan,-motionStep,motionStep);f.Tilt+=Math.Clamp(k.Tilt-f.Tilt,-motionStep,motionStep);f.MoveSpeed=k.Speed;}}
        }
        // Accent overlays are not allowed to revive a deliberately dark lane.
        var dark=fixtures.Where(f=>f.Intensity==0).Select(f=>f.Id).ToHashSet();
        // Shared-theme scene/contrast accents retain their hue family instead of reintroducing the old score palette.
        ThemeCue? activeTheme=sharedTheme?Themes.LastOrDefault(t=>t.Start<=time):null;
        Accents.Apply(fixtures,time,intensity,options,activeTheme);
        if(preserveDark)foreach(var f in fixtures.Where(f=>dark.Contains(f.Id))){f.Intensity=0;f.White=0;f.Ring=0;}
        Pulses.Apply(fixtures,time,intensity,pulseOptions);
    }
}
