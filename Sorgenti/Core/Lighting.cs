namespace PulseLight.Core;

public static class DmxUniverse {
 public static int Width(Fixture f)=>f.Moving?13:7;
 public static void Validate(IEnumerable<Fixture> fixtures) {
  var used=new HashSet<int>();
  foreach(var f in fixtures){MotionBounds.Validate(f);if(f.Address<1||f.Address+Width(f)-1>512)throw new InvalidDataException($"Indirizzo non valido: {f.Name}");for(int a=f.Address;a<f.Address+Width(f);a++)if(!used.Add(a))throw new InvalidDataException($"Canale sovrapposto: {a}");}
 }
 static byte B(int n)=>(byte)Math.Clamp(n,0,255);
 public static byte[] Frame(IEnumerable<Fixture> fixtures,bool blackout,bool allowInternalPar=true,IReadOnlyDictionary<int,StrobeValue>? strobes=null){var list=fixtures.ToList();Validate(list);var data=new byte[513];foreach(var original in list){var f=original;byte shutter=0;if(!blackout&&strobes!=null&&strobes.TryGetValue(f.Id,out var strobe)&&strobe.Level>0&&strobe.Speed>0){f=original.Copy();f.Intensity=Math.Clamp(strobe.Level,0,100);f.Mode="Manuale";shutter=B(strobe.Speed);if(strobe.White){f.Color=f.Moving?"#000000":"#FFFFFF";f.White=f.Moving?255:0;}}int a=f.Address;int rgb=Convert.ToInt32(f.Color[1..],16);byte r=B((rgb>>16)*Math.Clamp(f.RedGain,0,100)/100),g=B(((rgb>>8)&255)*Math.Clamp(f.GreenGain,0,100)/100),b=B((rgb&255)*Math.Clamp(f.BlueGain,0,100)/100);byte dim=B((int)Math.Round(f.Intensity*2.55));bool mainOff=blackout||dim==0;
    // A black scene, or a head with the white emitter disabled, needs a usable colour.
    // The strobe always operates on a copy. Respect every calibrated channel gain.
    if(!mainOff&&shutter>0&&r==0&&g==0&&b==0&&(!f.Moving||f.White*Math.Clamp(f.WhiteGain,0,100)<100)){
        if(f.Moving&&f.WhiteGain>0)f.White=255;
        else{
            r=B(255*Math.Clamp(f.RedGain,0,100)/100);
            g=B(255*Math.Clamp(f.GreenGain,0,100)/100);
            b=B(255*Math.Clamp(f.BlueGain,0,100)/100);
            if(r==0&&g==0&&b==0){mainOff=true;dim=0;}
        }
    }
    if(f.Moving){data[a]=MotionBounds.PanByte(f);data[a+1]=MotionBounds.TiltByte(f);data[a+2]=B(f.MoveSpeed);data[a+3]=blackout?(byte)0:dim;data[a+4]=mainOff?(byte)0:shutter;data[a+5]=mainOff?(byte)0:r;data[a+6]=mainOff?(byte)0:g;data[a+7]=mainOff?(byte)0:b;data[a+8]=mainOff?(byte)0:B(f.White*Math.Clamp(f.WhiteGain,0,100)/100);data[a+9]=DisabledLaserOutput.Instance.SafeChannelValue;data[a+10]=mainOff?(byte)0:B(f.Ring);data[a+11]=B(f.RingSpeed);data[a+12]=0;}else{data[a]=blackout?(byte)0:dim;data[a+1]=mainOff?(byte)0:r;data[a+2]=mainOff?(byte)0:g;data[a+3]=mainOff?(byte)0:b;data[a+4]=mainOff?(byte)0:shutter;data[a+5]=blackout?(byte)0:B(allowInternalPar&&f.Mode=="Auto PAR"?215:0);data[a+6]=blackout?(byte)0:B(f.EffectSpeed);}}return data;}
}
// Live heuristic; no claim of offline predictive drop recognition.
public sealed class RhythmEngine {
 double slow=.03,fast=.03,previous,beatTime=-100,interval=.5,epoch=-1,last=-1,phaseStart;int beat;string phase="Warm-up";
 readonly Queue<double> intervals=new();
 public double Bpm=>intervals.Count>=3?60/interval:0;public int Beats=>beat;public string Phase=>phase;
 public void Reset(){slow=fast=.03;previous=0;beatTime=-100;interval=.5;epoch=last=-1;phaseStart=0;beat=0;phase="Warm-up";intervals.Clear();}
 public void Observe(double t,double rms,double bass){if(!double.IsFinite(t)||!double.IsFinite(rms)||!double.IsFinite(bass))return;if(last>=0&&(t<last||t-last>2))Reset();if(epoch<0){epoch=t;phaseStart=t;}double dt=last<0 ? .08:Math.Clamp(t-last,.001,.25);last=t;double energy=Math.Clamp(.65*bass+.35*rms,0,1);slow+=(energy-slow)*(1-Math.Exp(-dt/5));fast+=(energy-fast)*(1-Math.Exp(-dt/.45));bool onset=energy>Math.Max(.022,slow*1.35)&&energy-previous>.009&&t-beatTime>.30;previous=energy;if(onset){var gap=t-beatTime;if(gap>=.33&&gap<=.85){intervals.Enqueue(gap);if(intervals.Count>8)intervals.Dequeue();var sorted=intervals.OrderBy(x=>x).ToArray();interval=sorted[sorted.Length/2];}beatTime=t;beat++;}if(t-epoch<3)return;string target=fast<.018?"Break":fast>Math.Max(.045,slow*1.6)?"Drop (stima)":fast>slow*1.12?"Build (stima)":"Groove";if(target!=phase&&t-phaseStart>1.5){phase=target;phaseStart=t;}}
 static int Step(int current,int target)=>Math.Abs(target-current)<=1?current:current+Math.Sign(target-current);
 static string Blend(string a,string b,double amount){int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int Channel(int shift)=>(int)Math.Round(((x>>shift)&255)*(1-amount)+((y>>shift)&255)*amount);return $"#{Channel(16):X2}{Channel(8):X2}{Channel(0):X2}";}
 public void Apply(IList<Fixture> fixtures,double t,int strength,bool move=true,bool alternate=false,bool mirrorTilt=false){if(last<0)return;double elapsed=Math.Clamp(t-beatTime,0,interval*2);double wave=.5+.5*Math.Cos(2*Math.PI*(beat+elapsed/interval)/4);double amp=Math.Clamp(strength,0,100)/100.0;string[] palette=phase.StartsWith("Drop")?["#784BFF","#21C7E9","#EC63A8","#506BFF"]:phase.StartsWith("Build")?["#BD6DFF","#FF9F60","#A072FD","#C779D9"]:["#3878DF","#976DDB","#20BBA9","#6271F0"];int section=(beat/8)%4;foreach(var f in fixtures){int group=RigGroups.Phase(f,alternate);double mix=group==0?wave:1-wave;f.Mode="Manuale";f.Color=Blend(f.Color,palette[(section+group)%palette.Length],.16);int target=(int)Math.Round(amp*(phase=="Break"?8:20+mix*32+Math.Clamp(fast*85,0,20)));f.Intensity=Math.Min(strength,(int)Math.Round(f.Intensity*.65+target*.35));if(f.Moving){if(move){int targetPan=(int)Math.Round(50+(group==0?1:-1)*12*Math.Sin(t*.32));int targetTilt=(int)Math.Round(45+(mirrorTilt&&group==1?-1:1)*8*Math.Cos(t*.24));f.Pan=Step(f.Pan,targetPan);f.Tilt=Step(f.Tilt,targetTilt);f.MoveSpeed=200;}f.White=0;f.Ring=0;}}}
}
