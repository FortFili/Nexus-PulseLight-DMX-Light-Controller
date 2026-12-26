namespace PulseLight.Core;

// Group assignment is independent of addresses, layout and saved scene values.
public static class RigGroups
{
    public static int Bank(Fixture f,bool alternate=false) => f.Group==2 ? 2 : Phase(f,alternate);
    public static string Name(Fixture f,bool alternate=false) => ((char)('A'+Bank(f,alternate))).ToString();
    public static int[] Banks(IEnumerable<Fixture> fixtures,bool alternate=false) => fixtures.Select(f=>Bank(f,alternate)).Distinct().OrderBy(x=>x).ToArray();
    public static void Assign(Fixture f,int group){
        if(group is <0 or >2)throw new ArgumentOutOfRangeException(nameof(group));
        if(group==2&&f.Group!=2)f.BinaryGroup=Phase(f);
        f.Group=group;
    }
    // Legacy binary map for mirror movement, parity and physical flash routing only.
    public static int Phase(Fixture f, bool alternate=false)
    {
        if(f.Moving) return f.Group is 0 or 1 ? f.Group : f.Group==2&&f.BinaryGroup>=0 ? f.BinaryGroup : f.Id==4?0:1;
        if(alternate) return f.Alternate>=0 ? f.Alternate : f.Id is 1 or 3 or 7 ? 0:1;
        return f.Group is 0 or 1 ? f.Group : f.Group==2&&f.BinaryGroup>=0 ? f.BinaryGroup : f.Id is 1 or 2 ? 0:1;
    }
}
public record Aim(double Yaw,double Elevation,double X,double Y,double Z);
public static class PreviewGeometry
{
    // Only the visual coordinate system is calibrated; no DMX bytes are changed.
    public static Aim Direction(Fixture f,double? pan=null,double? tilt=null)
    {
        double p=MotionBounds.Pan(f,pan??f.Pan), t=MotionBounds.Tilt(f,tilt??f.Tilt);
        p=MotionBounds.OutputPan(f,p);t=MotionBounds.OutputTilt(f,t);
        // A 180 degree roll about the forward axis reverses both local axes.
        if(f.Suspended){p=100-p;t=100-t;}
        double yaw=(p-50)*4.5*(f.PreviewReversePan?-1:1)+f.PreviewYaw;
        double elevation=(50-t)*1.8*(f.PreviewReverseTilt?-1:1)+f.PreviewPitch;
        double a=yaw*Math.PI/180,e=elevation*Math.PI/180;
        return new(yaw,elevation,Math.Sin(a)*Math.Cos(e),-Math.Cos(a)*Math.Cos(e),Math.Sin(e));
    }
}
public enum Preset { Solid, Breathe, ColorDrift, GroupWave, AlternatePar, Chase, MirrorSweep, MirrorOrbit, RingChase, Ambient, Finale, ColorCross, Pendulum, Fan, ZoneCascade, FigureEight, RelaySingle, PairExchange, CenterBloom, WhiteWash, WarmSweep, HeadAnswer, ColorSplit, ReverseRibbon, OuterFrame, SideDialogue, TwinArc, CrossTilt, HeadFocus, FrontFill, ParRibbon, BassKick, PrismShift, SideCut, HeadWeave }
public static class Effects
{
    // Default pacing retained for existing callers. The desk uses its adjustable EffectPace.
    public static double LivePace=2.0;
    public static bool Moves(Preset p)=>p is Preset.MirrorSweep or Preset.MirrorOrbit or Preset.AlternatePar or Preset.Finale or Preset.Pendulum or Preset.Fan or Preset.FigureEight or Preset.HeadAnswer or Preset.TwinArc or Preset.CrossTilt or Preset.HeadFocus or Preset.HeadWeave;
    public static string Label(Preset p)=>p switch {
        Preset.Solid=>"Colore fisso", Preset.Breathe=>"Respiro luminoso", Preset.ColorDrift=>"Dissolvenza colori", Preset.GroupWave=>"Onda gruppi A/B/C", Preset.AlternatePar=>"PAR pari/dispari + teste speculari", Preset.Chase=>"Inseguimento morbido", Preset.MirrorSweep=>"Teste: sweep speculare", Preset.MirrorOrbit=>"Teste: orbita speculare", Preset.RingChase=>"Teste: anello RGB", Preset.Ambient=>"Atmosfera lounge",Preset.ColorCross=>"Dissolvenza incrociata",Preset.Pendulum=>"Pendolo",Preset.Fan=>"Ventaglio",Preset.ZoneCascade=>"Cascata spaziale",Preset.FigureEight=>"Traiettoria a otto", Preset.RelaySingle=>"Staffetta singola",Preset.PairExchange=>"Risposta a coppie",Preset.CenterBloom=>"Apertura dal centro",Preset.WhiteWash=>"Bianco RGBW",Preset.WarmSweep=>"Ambra / rosso",Preset.HeadAnswer=>"Teste: risposta",Preset.ColorSplit=>"Colore per gruppi",Preset.ReverseRibbon=>"Nastro inverso",Preset.OuterFrame=>"Cornice simmetrica",Preset.SideDialogue=>"Dialogo A/B",Preset.TwinArc=>"Archi speculari",Preset.CrossTilt=>"Tilt incrociato",Preset.HeadFocus=>"Focus teste",Preset.FrontFill=>"Fondo coordinato",Preset.ParRibbon=>"PAR · nastro cromatico sovrapposto",
        Preset.BassKick=>"BASS KICK · impulsi dimmer sul beat",Preset.PrismShift=>"PRISM · colori indipendenti",
        Preset.SideCut=>"SIDE CUT · tagli alternati A/B/C",Preset.HeadWeave=>"HEAD WEAVE · traiettorie intrecciate",_=>"Finale dinamico" };
    static readonly string[] colors=["#FF4000","#A040FF","#007FFF","#00D9AC","#FFB000","#FF4080"];
    static string Blend(string a,string b,double v){int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int C(int shift)=>(int)Math.Round(((x>>shift)&255)*(1-v)+((y>>shift)&255)*v);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    static string Palette(double phase,string[] palette){double q=((phase%palette.Length)+palette.Length)%palette.Length;int k=(int)q;return Blend(palette[k],palette[(k+1)%palette.Length],q-k);}
    static int Step(int current,int target)=>current+Math.Clamp(target-current,-1,1);
    // Time-based, smooth effects. No hardware macros, laser or strobe.
    // The caller owns scope, timing, blackout and explicit permission for motion.
    public static void Apply(Preset preset,IList<Fixture> scope,double seconds,int bpm,int maxIntensity,bool move,bool alternate,bool mirrorTilt,string[]? customColors=null)
    {
        if(!double.IsFinite(seconds))return;
        double t=Math.Max(0,seconds)*Math.Clamp(bpm,30,180)/60.0;
        double limit=Math.Clamp(maxIntensity,0,100);
        var palette=customColors is {Length:>0} && customColors.All(EffectFavorite.ValidColor) ? customColors : colors;
        var ordered=scope.OrderBy(f=>f.Id).ToArray();
        if(preset==Preset.ParRibbon){ParRibbon.ApplyManual(ordered,t,limit,palette);return;}
        var banks=RigGroups.Banks(ordered);
        for(int i=0;i<ordered.Length;i++){
            var f=ordered[i]; int g=RigGroups.Phase(f,alternate||preset==Preset.AlternatePar);
            double sign=g==0?1:-1;
            int bank=RigGroups.Bank(f),lane=Array.IndexOf(banks,bank);
            double angle=banks.Length==3?lane*Math.Tau/3:bank==2?lane*Math.PI:bank*Math.PI;
            double wave=.5+.5*Math.Cos(Math.PI*t/2+g*Math.PI);
            double level=.75; string color=f.Color; int ring=0;
            switch(preset){
                case Preset.Solid: if(customColors is {Length:>0})color=palette[0];level=1;break;
                case Preset.Breathe:if(customColors is {Length:>0})color=palette[0];level=.20+.65*(.5+.5*Math.Cos(t*Math.PI/4));break;
                case Preset.ColorDrift: color=Palette(t/8+i*.25,palette);break;
                case Preset.GroupWave:color=bank==2&&palette.Length==2?Blend(palette[0],palette[1],.5):Palette(t/16+bank*(palette.Length==2?1:2),palette);level=.18+.72*(.5+.5*Math.Cos(Math.PI*t/2+angle));break;
                case Preset.AlternatePar:color=Palette(t/16+g*(palette.Length==2?1:2),palette);level=.18+.72*(.5+.5*Math.Cos(Math.PI*t/2+g*Math.PI));break;
                case Preset.Chase:color=Palette(t/12,palette);level=.12+.80*(.5+.5*Math.Cos(Math.PI*t/2-i*Math.Tau/Math.Max(1,ordered.Length)));break;
                case Preset.MirrorSweep: case Preset.MirrorOrbit:color=Palette(t/12+g,palette);level=.55;break;
                case Preset.RingChase:color=Palette(t/12,palette);level=.28;ring=30;break;
                case Preset.Ambient:color=Palette(t/24+g*.6,palette);level=.18+.24*wave;break;
                case Preset.ColorCross:color=Blend(palette[0],palette[1%palette.Length],.5+.5*Math.Sin(t*Math.PI/8+g*Math.PI));level=.65;break;
                case Preset.Pendulum:color=Palette(t/16+g,palette);level=.60;break;
                case Preset.Fan:color=Palette(t/16+g,palette);level=.42+.42*wave;break;
                case Preset.ZoneCascade:color=Palette(t/8+i*.5,palette);level=.20+.72*Math.Pow(.5+.5*Math.Cos(Math.PI*t/4-i*Math.Tau/Math.Max(1,ordered.Length)),2);break;
                case Preset.FigureEight:color=Palette(t/16+g,palette);level=.55+.25*wave;break;
                case Preset.RelaySingle:{double q=t/2;int k=(int)Math.Floor(q);double u=q-k;u=u*u*(3-2*u);level=(i==k%ordered.Length?1-u:0)+(i==(k+1)%ordered.Length?u:0);color=Palette(t/16+i*.3,palette);break;}
                case Preset.PairExchange:level=.14+.86*(.5+.5*Math.Cos(t*Math.PI/4+(i/2)*Math.PI));color=Palette(i/2+t/24,palette);break;
                case Preset.CenterBloom:level=.15+.85*(.5+.5*Math.Cos(t*Math.PI/4-Math.Abs(i-(ordered.Length-1)/2.0)*1.3));color=Palette(t/16,palette);break;
                case Preset.WhiteWash:color=f.Moving?"#000000":"#FFFFFF";level=.75;break;
                case Preset.WarmSweep:color=Blend("#FF3818","#FFCF67",.5+.5*Math.Sin(t*Math.PI/8-i*.55));level=.25+.7*wave;break;
                case Preset.HeadAnswer:color=Palette(t/16+g,palette);level=.18+.72*wave;break;
                case Preset.ColorSplit:color=bank==2&&palette.Length==2?Blend(palette[0],palette[1],.5):palette[bank%palette.Length];level=.72;break;
                case Preset.ReverseRibbon:color=palette[0];level=.42+.42*(.5+.5*Math.Cos(Math.PI*t/4+i*Math.Tau/Math.Max(1,ordered.Length)));break;
                case Preset.OuterFrame:color=palette[0];level=.42+.42*(.5+.5*Math.Cos(Math.PI*t/4+Math.Abs(i-(ordered.Length-1)/2.0)*1.1));break;
                case Preset.SideDialogue:color=bank==2&&palette.Length==2?Blend(palette[0],palette[1],.5):palette[bank%palette.Length];level=.45+.40*(.5+.5*Math.Cos(Math.PI*t/4+angle));break;
                case Preset.TwinArc:color=palette[0];level=.68;break;
                case Preset.CrossTilt:color=palette[g%palette.Length];level=.66;break;
                case Preset.HeadFocus:color=palette[f.Moving?0:1%palette.Length];level=f.Moving?.80:.45;break;
                case Preset.FrontFill:color=palette[0];level=f.Moving?.46:.76;break;
                case Preset.BassKick:color=palette[(bank+i/2)%palette.Length];level=.08+.88*Math.Pow(Math.Max(0,Math.Cos(Math.PI*t)),6);break;
                case Preset.PrismShift:color=Palette(t/3+i*.72,palette);level=.30+.64*(.5+.5*Math.Sin(t*Math.PI/2+i*.9));break;
                case Preset.SideCut:color=palette[bank%palette.Length];level=.10+.88*Math.Pow(.5+.5*Math.Cos(Math.PI*t+g*Math.PI+i*.37),3);break;
                case Preset.HeadWeave:color=Palette(t/8+g*.8,palette);level=f.Moving?.77:.24+.35*wave;break;
                case Preset.Finale:color=Palette(t/6+g*(palette.Length==2?1:2),palette);level=.30+.60*wave;ring=40;break;
            }
            f.SetColor(color); f.Intensity=(int)Math.Round(limit*level);if(f.Moving){if(preset==Preset.WhiteWash&&f.Intensity>0)f.White=255;f.Ring=limit>0?ring:0;f.RingSpeed=80;
                if(move && (preset is Preset.MirrorSweep or Preset.MirrorOrbit or Preset.AlternatePar or Preset.Finale or Preset.Pendulum or Preset.Fan or Preset.FigureEight or Preset.HeadAnswer or Preset.TwinArc or Preset.CrossTilt or Preset.HeadFocus or Preset.HeadWeave)){
                    int pan=(int)Math.Round(50+sign*12*Math.Sin(t*Math.PI/16));
                    int tilt=(int)Math.Round(50+(mirrorTilt?sign:1)*8*Math.Cos(t*Math.PI/16));
                    if(preset==Preset.MirrorSweep)tilt=50;
                    if(preset==Preset.HeadAnswer){pan=(int)Math.Round(50+sign*12*Math.Sin(t*Math.PI/8));tilt=(int)Math.Round(50+8*Math.Cos(t*Math.PI/8+g*Math.PI));}
                    if(preset==Preset.Pendulum){pan=50;tilt=(int)Math.Round(50+sign*10*Math.Sin(t*Math.PI/12));}
                    if(preset==Preset.FigureEight){pan=(int)Math.Round(50+sign*12*Math.Sin(t*Math.PI/12));tilt=(int)Math.Round(50+(mirrorTilt?sign:1)*8*Math.Sin(t*Math.PI/6));}
                    if(preset==Preset.TwinArc){pan=(int)Math.Round(50+sign*10*Math.Sin(t*Math.PI/12));tilt=(int)Math.Round(50+6*Math.Cos(t*Math.PI/12));}
                    if(preset==Preset.CrossTilt){pan=(int)Math.Round(50+sign*6*Math.Sin(t*Math.PI/16));tilt=(int)Math.Round(50+sign*8*Math.Cos(t*Math.PI/12));}
                    if(preset==Preset.HeadWeave){pan=(int)Math.Round(50+sign*11*Math.Sin(t*Math.PI/8+i*.35));tilt=(int)Math.Round(50+8*Math.Cos(t*Math.PI/12+g*Math.PI));}
                    if(preset==Preset.HeadFocus){pan=(int)Math.Round(50+sign*5*Math.Sin(t*Math.PI/16));tilt=48;}
                    if(preset==Preset.Fan){pan=(int)Math.Round(50+sign*(4+10*(.5+.5*Math.Cos(t*Math.PI/8))));tilt=54;}
                    pan=(int)Math.Round(Math.Clamp(f.ShowPanCenter+(pan-50)*f.ShowMotionGain/100.0,0,100));tilt=(int)Math.Round(Math.Clamp(f.ShowTiltCenter+(tilt-50)*f.ShowMotionGain/100.0,0,100));f.Pan=Step(f.Pan,pan);f.Tilt=Step(f.Tilt,tilt);f.MoveSpeed=200;
                }
            }
        }
    }
}

public sealed class EffectFavorite
{
    public string Name {get;set;}="";
    public Preset Preset {get;set;}
    public int Bpm {get;set;}=90;
    public int Level {get;set;}=45;
    public bool Motion {get;set;}
    public int Scope {get;set;}
    public int[] SelectedIds {get;set;}=[];
    public string[] Colors {get;set;}=[];
    public static bool ValidColor(string? s)=>System.Text.RegularExpressions.Regex.IsMatch(s??"","^#[0-9A-Fa-f]{6}$");
    public bool IsValid()=>!string.IsNullOrWhiteSpace(Name)&&Name.Length<=40&&Enum.IsDefined(Preset)&&Bpm is >=30 and <=180&&Level is >=0 and <=100&&Scope is >=0 and <=6&&SelectedIds!=null&&SelectedIds.All(id=>id is >=1 and <=7)&&Colors!=null&&(Colors.Length==0||Colors.Length==2&&Colors.All(ValidColor));
}
public static class AddressPatch
{
    public static void Validate(IEnumerable<Fixture> fixtures,IReadOnlyDictionary<int,int> changes)
    {
        var copies=fixtures.Select(f=>f.Copy()).ToList();
        foreach(var item in changes){var f=copies.SingleOrDefault(x=>x.Id==item.Key)??throw new InvalidDataException("Fixture sconosciuta");f.Address=item.Value;}
        DmxUniverse.Validate(copies);
    }
}
