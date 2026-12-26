using PulseLight.Core;
using System.Numerics;

internal static class DigitalBench {
    internal static (int gaps,int mobile,int swaps,int steps,int total) Run(string style){
        var settings=new MusicSettings();
        var director=new DigitalPhrasing();
        var gate=new DigitalEspGate();
        int dark=0,mobile=0,swaps=0,steps=0,total=0;
        int ms=Math.Max(settings.DigitalEspMinMs,150),mm=Math.Max(settings.DigitalEspMinMs,188);
        byte previous=0,lastMobile=0;
        double lastChange=-1,lastM=-1;
        for(int i=0;i<800;i++){
            double t=i*.04;long beat=(long)(t*2);
            bool kick=t-beat*.5<.06;
            var frame=new DigitalMusicFrame(t,kick?.84:.46,kick?.86:.40,.5,.36,beat+1,false,kick){
                Kick=kick?.82:0,Tempo=120,LastBeatAt=beat*.5,BarBeat=(int)(beat%4)};
            var step=director.Next(frame,t,style,settings.EffectPace*settings.DigitalPace/100);
            steps=step.Index+1;
            var raw=DigitalMusicLooks.Esp(frame,ms,style,1,mm);
            var (c,m)=gate.Apply(raw,frame,ms,mm);
            if((c&192)!=0||m>1)throw new Exception("extra channel");
            if(c==0)dark++;
            total+=BitOperations.PopCount((uint)c);
            mobile+=m;
            if(c!=previous){
                if(t-lastChange<ms*.001-1e-6)throw new Exception("kitchen minimum");
                swaps++;previous=c;lastChange=t;
            }
            if(m!=lastMobile){
                if(t-lastM<mm*.001-1e-6)throw new Exception("mobile minimum");
                lastMobile=m;lastM=t;
            }
        }
        var quiet=new DigitalMusicFrame(32,0,0,0,0,0,true,false);
        if(gate.Apply((63,1),quiet,ms,mm)!=(0,0))throw new Exception("silence");
        Console.WriteLine($"{style} · 800 frames · kitchen dark {dark}, mobile on {mobile}, changes {swaps}, steps {steps}, mean kitchen {total/800.0:F2}");
        return (dark,mobile,swaps,steps,total);
    }
}
