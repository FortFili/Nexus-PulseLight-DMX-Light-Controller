namespace PulseLight.Core;
public enum LaserPreviewMode { Off, Manual, Music, Effects }
public sealed class LaserPreviewSettings {
    public LaserPreviewMode Mode{get;set;}=LaserPreviewMode.Off;
    public int Level{get;set;}=70;
    public string Color{get;set;}="#4AF7A2";
    public int[] Heads{get;set;}=[4,5];
    public LaserPreviewSettings Copy()=>new(){Mode=Mode,Level=Level,Color=Color,Heads=Heads.ToArray()};
    public bool IsValid()=>Enum.IsDefined(Mode)&&Level is >=0 and <=100&&EffectFavorite.ValidColor(Color)&&Heads!=null&&Heads.Distinct().Count()==Heads.Length&&Heads.All(i=>i is 4 or 5);
}
public static class LaserPreview {
    public static double Level(LaserPreviewSettings cfg,Fixture head,bool blackout,bool musicReady,ConcertCue? cue,double time,ConcertSample? sample,ConcertPlayback? playback=null,int master=100){
        if(blackout||!head.Moving||!cfg.Heads.Contains(head.Id)||cfg.Mode==LaserPreviewMode.Off)return 0;
        if(cfg.Mode==LaserPreviewMode.Manual)return cfg.Level/100.0;
        if(cfg.Mode==LaserPreviewMode.Effects)return 0;
        if(!musicReady||cue==null||sample==null||head.Role==FixtureRole.Disabled)return 0;
        if(playback!=null)return Math.Clamp(playback.LaserAt(time,head.Id)*Math.Clamp(master,0,100)/100.0*Math.Clamp(head.MusicGain,0,100)/100.0*cfg.Level/100.0,0,1);
        double progress=Math.Clamp((time-cue.Start)/Math.Max(.1,cue.End-cue.Start),0,1);
        double level=cue.Section switch{MusicSection.Build=>.15+.45*progress,MusicSection.Drop=>.65+.35*sample.High,MusicSection.Groove=>.20+.35*sample.Mid,_=>0};
        return level*cfg.Level/100.0;
    }
}
// Laser come canale della scena musicale: ConcertPlayback.Compile chiama Target per ogni testa e ogni frame,
// poi applica la stessa dissolvenza del dimmer. Il laser segue quindi look, fasi, gruppi e FadePercent dello show.
public static class LaserScene {
    static double Weight(ConcertLook look)=>look switch{
        ConcertLook.Dawn or ConcertLook.Release=>0,
        ConcertLook.Silk=>.45,ConcertLook.Drift=>.50,ConcertLook.CrossWash or ConcertLook.SplitColors=>.60,ConcertLook.TravelingWave=>.70,
        ConcertLook.RisingFan=>.80,ConcertLook.Tension=>.90,_=>1};
    // headLevel: livello 0..1 che il look assegna alla testa prima della dissolvenza.
    public static double Target(ConcertCue cue,double headLevel,ConcertSample sample){
        double level=Weight(cue.Look)*Math.Clamp(double.IsFinite(headLevel)?headLevel:0,0,1);
        if(cue.Section==MusicSection.Drop)level*=.85+.15*Math.Clamp(sample.High,0,1);
        return Math.Clamp(level,0,1);
    }
    // 0.29.3 - laser dentro la coreografia automatica. Parte dal livello del look (Target a 3 argomenti) e aggiunge, sempre in modo
    // continuo 0..1 (la dissolvenza del dimmer lo filtra: nessun on/off a frame singolo):
    // build = rampa con respiro sul beat, abbassamento negli ultimi 0.30 s prima del drop; ingresso drop = picco che decade in 0.5 s;
    // drop = accento sul beat, le due teste si alternano (una sul beat, l'altra sul contrattempo); burst di strobo = laser al massimo,
    // tra un burst e l'altro scende. Dawn/Release restano spenti (peso 0 nel look). Uscita sempre limitata a 0-1.
    public static double Target(ConcertCue cue,double headLevel,ConcertSample sample,double beatFraction,double sinceCue,double untilCueEnd,bool nextIsDrop,bool strobeActive,int headIndex){
        double level=Target(cue,headLevel,sample);
        if(level<=0)return 0;
        double fraction=double.IsFinite(beatFraction)?beatFraction-Math.Floor(beatFraction):0;
        double onBeat=Math.Exp(-4*fraction),offBeat=Math.Exp(-4*((fraction+.5)%1));
        double since=double.IsFinite(sinceCue)?Math.Max(0,sinceCue):0,remain=double.IsFinite(untilCueEnd)?Math.Max(0,untilCueEnd):9;
        double accent=headIndex%2==0?onBeat:offBeat;
        switch(cue.Section){
            case MusicSection.Build:{
                double progress=Math.Clamp(since/Math.Max(.1,since+remain),0,1);
                level*=(.30+.70*progress)*(.70+.30*onBeat);
                if(nextIsDrop&&remain<.30)level*=.15+.85*Math.Clamp(remain/.30,0,1);
                break;}
            case MusicSection.Drop:{
                level*=.78+.22*accent;
                level=strobeActive?Math.Max(level,.95):level*.82;
                level+=(1-level)*Math.Clamp(1-since/.5,0,1);
                break;}
            case MusicSection.Groove:level*=.85+.15*accent;break;
        }
        return Math.Clamp(level,0,1);
    }
}
// Uscita fisica laser: CH10 delle UKING (offset 9 dall'indirizzo), valore DMX 0-255.
// Spenta di default: si arma dalla pagina Laser, per sessione, dopo il disclaimer; esce solo con DMX live.
// Il livello e' lo stesso calcolato da LaserPreview.Level (Manual, Music, Effects, blackout, teste selezionate).
public interface ILaserOutput { bool IsEnabled{get;} byte SafeChannelValue{get;} byte ChannelValue(double level); }
public sealed class DisabledLaserOutput : ILaserOutput {
    public static DisabledLaserOutput Instance{get;}=new();
    private DisabledLaserOutput(){}
    public bool IsEnabled=>false;
    public byte SafeChannelValue=>0;
    public byte ChannelValue(double level)=>0;
}
public sealed class DmxLaserOutput : ILaserOutput {
    public bool IsEnabled{get;private set;}
    public byte SafeChannelValue=>0;
    public void Arm()=>IsEnabled=true;
    public void Disarm()=>IsEnabled=false;
    public byte ChannelValue(double level)=>IsEnabled&&double.IsFinite(level)?(byte)Math.Clamp((int)Math.Round(level*255.0),0,255):(byte)0;
}
public static class LaserChannel {
    public const int Offset=9; // CH10
    public static byte[] Apply(byte[] frame,IEnumerable<Fixture> fixtures,ILaserOutput output,Func<Fixture,double> level){
        if(frame.Length!=513||!output.IsEnabled)return frame;
        foreach(var f in fixtures){if(!f.Moving)continue;int i=f.Address+Offset;if(i<1||i>512)continue;frame[i]=output.ChannelValue(level(f));}
        return frame;
    }
}
