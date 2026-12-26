namespace PulseLight.Core;

// Deterministic spatial arrangement layered on the original concert score.
// No new hardware shutter, laser or fixture macros are generated here.
public static class SpatialDirector
{
    static readonly string[][] Palettes = [
        ["#E52C40","#FFAF42"], ["#C344C9","#FFD4A0"], ["#FF7138","#8846DE"],
        ["#F8E8CF","#D02D4C"], ["#FCE4C1","#FF8E35"], ["#DF367F","#F6D651"],
        ["#B5304F","#F27252"], ["#A15AE0","#FAE9FF"], ["#F5F5FF","#294C9A"], ["#C23E71","#FFFFFF"], ["#F6CB86","#B35936"], ["#176B8A","#FFC884"] ];
    static double Unit(double x)=>Math.Clamp(x,0,1);
    static double Smooth(double x){x=Unit(x);return x*x*(3-2*x);}
    static string Mix(string a,string b,double x){int l=Convert.ToInt32(a[1..],16),r=Convert.ToInt32(b[1..],16);int C(int s)=>(int)Math.Round(((l>>s)&255)*(1-x)+((r>>s)&255)*x);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    public static void Render(ConcertScore score,IList<Fixture> fixtures,double pos,MusicSettings cfg,bool mirrorTilt,int[] priorPan,int[] priorTilt,EditorialCue? editorial=null,DriveProfile? profile=null)
    {
        var cue=score.CueAt(pos);var sample=score.SampleAt(pos);double beat=Math.Max(0,score.BeatPosition(pos));
        var pars=fixtures.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled).OrderBy(f=>f.X).ThenBy(f=>f.Y).ThenBy(f=>f.Id).ToArray();
        var heads=fixtures.Where(f=>f.Moving&&f.Role!=FixtureRole.Disabled).OrderBy(f=>f.X).ThenBy(f=>f.Id).ToArray();
        double progress=Unit((pos-cue.Start)/Math.Max(.1,cue.End-cue.Start));
        double confidence=score.BeatConfidence;int phrase=cue.Phrase;
        // Palette selected at phrase scale, not by volatile instantaneous spectral changes.
        var palette=editorial!=null?new[]{editorial.Palette.A,editorial.Palette.B}:Palettes[(phrase*5+(int)Math.Round(score.Bpm))%Palettes.Length];
        var (first,last)=score.SectionSpan(phrase);
        double sectionProgress=Unit((pos-score.Cues[first].Start)/Math.Max(.1,score.Cues[last].End-score.Cues[first].Start));
        bool automaticColor=!cfg.CustomPalette&&string.IsNullOrEmpty(cfg.SceneFor(cue.Section));
        double intensity=cfg.SpatialContrast/100.0;
        double sectionMotion=cue.Section switch{MusicSection.Intro=>.38,MusicSection.Break=>.32,MusicSection.Groove=>.68,MusicSection.Build=>.55+.45*progress,MusicSection.Drop=>1,_=>.45};
        sectionMotion*=.75+.25*Math.Sqrt(Unit(sample.Energy));
        double phase=beat*Math.Tau/8*cfg.MotionPace/100.0*ShowPace.Factor(cfg,cue.Section);
        // One spatial handover over at least two beats; complementary envelopes, no flash train.
        double clock=beat*ShowPace.Factor(cfg,cue.Section)/(cue.Section==MusicSection.Drop?2:cue.Section==MusicSection.Build?2:3);int slot=(int)Math.Floor(clock);double blend=Smooth(clock-slot);
        int n=Math.Max(1,pars.Length);
        for(int j=0;j<fixtures.Count;j++){
            var f=fixtures[j];if(f.Role==FixtureRole.Disabled){f.Intensity=0;f.White=0;f.Ring=0;f.Pan=priorPan[j];f.Tilt=priorTilt[j];continue;}
            int index=Array.IndexOf(pars,f),head=Array.IndexOf(heads,f);double cap=cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0;
            if(!f.Moving && cfg.SpatialDirector && confidence>=.08 && f.Zone==ZonePattern.Auto && f.Role==FixtureRole.Independent && string.IsNullOrEmpty(cfg.SceneFor(cue.Section)) && (cue.Section is MusicSection.Groove or MusicSection.Build or MusicSection.Drop)){
                int p=Math.Max(0,index)%n;
                double envelope=1;double contrast=intensity;
                if(cue.Section is MusicSection.Groove or MusicSection.Build or MusicSection.Drop){
                    int motif=editorial?.Motif switch{EditorialMotif.Staircase=>0,EditorialMotif.CenterOut=>1,EditorialMotif.OutsideIn=>6,EditorialMotif.Counterpoint=>2,EditorialMotif.Ribbon or EditorialMotif.Diagonal=>3,EditorialMotif.Answer=>4,EditorialMotif.Ensemble=>5,_=>cue.Look switch{ConcertLook.DropRelay=>0,ConcertLook.RisingFan or ConcertLook.DropFanOut=>1,ConcertLook.SplitColors or ConcertLook.DropExchange=>2,ConcertLook.TravelingWave or ConcertLook.DropCascade=>3,ConcertLook.DropAnswer or ConcertLook.Tension=>4,ConcertLook.ImpactFan=>5,_=>phrase%5}};
                    if(motif==0&&contrast>=.8)contrast=1;
                    int a=slot%n,b=(slot+1)%n;
                    double relay=(p==a?1-blend:0)+(p==b?blend:0);
                    double distance=Math.Abs(p-(n-1)/2.0);
                    envelope=motif switch{
                        0=>relay,
                        1=>.15+.85*Smooth(.5+.5*Math.Cos(beat*Math.PI/4-distance*1.35)),
                        2=>.17+.83*Smooth(.5+.5*Math.Cos(beat*Math.PI/4+p*Math.PI)),
                        3=>.18+.82*Smooth(.5+.5*Math.Cos(beat*Math.PI/4-p*Math.Tau/n)),
                        6=>.15+.85*Smooth(.5+.5*Math.Cos(beat*Math.PI/4+distance*1.35)),
                        4=>.22+.78*Smooth(.5+.5*Math.Cos(beat*Math.PI/6+(p<n/2?0:Math.PI))),_=>1 };
                }
                // Do not multiply two unrelated dimmer patterns: a relay owns its dimmer lane.
                double baseLevel=cue.Section==MusicSection.Drop?.72+.25*cue.Energy:.45+.35*cue.Energy;
                double target=cap*baseLevel*envelope*(cfg.Style==MusicStyle.Chill?.6:cfg.Style==MusicStyle.Cinematic?.8:1);
                f.Intensity=(int)Math.Round(Math.Min(cap,f.Intensity*(1-contrast)+target*contrast));
            }
            if(cfg.SpatialDirector&&automaticColor){
                double x=f.Moving?head%2:Math.Max(0,index)%2;
                if(cue.Section is MusicSection.Intro or MusicSection.Break)x=.15;
                x=Unit(.65*x+.35*Smooth(.5+.5*Math.Cos(beat*Math.PI/8)));if(f.ColorShift!=0)x=.5+.5*Math.Cos(Math.PI*x+Math.Tau*f.ColorShift/6);
                f.SetColor(Mix(palette[0],palette[1],x));
            }
            if(!f.Moving)continue;
            if(cfg.SpatialDirector&&f.Role==FixtureRole.Independent&&f.Zone==ZonePattern.Auto&&string.IsNullOrEmpty(cfg.SceneFor(cue.Section))&&heads.Length>1&&(cue.Section is MusicSection.Groove or MusicSection.Build or MusicSection.Drop)){
                int h=Math.Max(0,head);double offset=h/(double)heads.Length;double sweep=.5+.5*Math.Cos(Math.Tau*(beat/6-offset));
                double response=editorial?.Motif switch{EditorialMotif.Answer or EditorialMotif.Counterpoint=>.16+.84*Smooth(sweep),EditorialMotif.Staircase or EditorialMotif.Ribbon=>.22+.78*Smooth(sweep),_=>.58+.42*Smooth(sweep)};
                f.Intensity=(int)Math.Round(Math.Min(cap,f.Intensity*(1-intensity)+cap*(.45+.40*cue.Energy)*response*intensity*(cfg.Style==MusicStyle.Chill?.6:cfg.Style==MusicStyle.Cinematic?.8:1)));
            }
            if(cfg.NativeWhite&&automaticColor&&f.Intensity>0){
                double entry=1-Smooth((pos-cue.Start)/Math.Max(.4,60/Math.Clamp(score.Bpm,60,200)*2));
                double nextDrop=last+1<score.Cues.Count&&score.Cues[last+1].Section==MusicSection.Drop&&cue.Section==MusicSection.Build?Smooth(1-(score.Cues[last].End-pos)/Math.Max(.5,120/Math.Clamp(score.Bpm,60,200))):0;
                double white=cue.Section==MusicSection.Drop&&cue.Look==ConcertLook.ImpactFan?entry*.9:cue.Section==MusicSection.Build?.18+.48*Smooth(sectionProgress):phrase%4==0?.60:phrase%4==2?.20:0;
                if(editorial?.Motif==EditorialMotif.Answer&&head%2==phrase%2)white=Math.Max(white,.72*Smooth(.5+.5*Math.Cos(beat*Math.PI/6)));
                white=Math.Max(white,.80*nextDrop);
                if(white>0){f.Color=Mix(f.Color,"#000000",white);f.White=(int)Math.Round(255*white);}
            }
            if(!cfg.SpatialDirector)continue;
            // Mirror with calibrated centers by default. Independent mode adds phase offset.
            double sign=RigGroups.Phase(f)==0?1:-1;double a0=phase+(cfg.MirrorMotion?0:head*Math.PI/2);
            double pan,tilt;
            int path=cue.Section switch{MusicSection.Intro=>0,MusicSection.Break=>0,MusicSection.Build=>1,MusicSection.Drop=>2+phrase%3,_=>phrase%3};
            if(editorial?.Heads is HeadDrawing.Orbit)path=2;else if(editorial?.Heads is HeadDrawing.Diagonal)path=3;else if(editorial?.Heads is HeadDrawing.Sweep)path=4;
            // Energetic sections choose distinct trajectories; the existing range,
            // per-frame slew, mirror calibration and user velocity remain authoritative.
            var kind=MusicDrive.Effective(profile?.Kind??DriveKind.Groove,cfg.Style,cue.Section);
            if(profile!=null&&cue.Section==MusicSection.Drop&&MusicDrive.Driving(kind))path=2+phrase%3;
            switch(path){case 0:pan=Math.Sin(a0*.5);tilt=.35*Math.Cos(a0*.5);break;
                case 1:pan=Math.Sin(a0);tilt=.55*Math.Cos(a0*.5);break;
                case 2:pan=Math.Sin(a0);tilt=.7*Math.Cos(a0);break;
                case 3:pan=Math.Sin(a0);tilt=.65*Math.Sin(a0*2);break;
                default:pan=.65*Math.Sin(a0)+.35*Math.Sin(a0*.5);tilt=.7*Math.Cos(a0*.75);break;}
            double gain=Math.Clamp(cfg.MotionRange,0,20)*Math.Clamp(f.ShowMotionGain,0,100)/100.0*sectionMotion;
            if(cfg.Style==MusicStyle.Chill)gain*=.55;
            double wantedPan=f.ShowPanCenter+(cfg.MirrorMotion?sign:1)*gain*pan;
            double wantedTilt=f.ShowTiltCenter+(mirrorTilt&&cfg.MirrorMotion?sign:1)*gain*tilt;
            int targetP=(int)Math.Round(Math.Clamp(wantedPan,0,100)),targetT=(int)Math.Round(Math.Clamp(wantedTilt,0,100));
            f.Pan=priorPan[j]+Math.Clamp(targetP-priorPan[j],-2,2);f.Tilt=priorTilt[j]+Math.Clamp(targetT-priorTilt[j],-2,2);
            int speed=(int)Math.Round(cfg.MotionVelocity*(.55+.45*sectionMotion));f.MoveSpeed=255-(int)Math.Round(Math.Clamp(speed,0,100)*2.55);
        }
    }
}
