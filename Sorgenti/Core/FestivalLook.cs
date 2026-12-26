namespace PulseLight.Core;

// A deterministic spatial lighting grammar. Each motif has a distinct assignment
// of PAR roles and moving-head roles. There are no hardware flash/laser commands.
public static class FestivalLook
{
    public readonly record struct Look(double Level,double Mix,double WhiteAccent,double Pan,double Tilt,int Ring);
    static double Unit(double x)=>Math.Clamp(x,0,1);
    static double Ease(double x){x=Unit(x);return x*x*(3-2*x);}
    static int Mod(int x,int n)=>(x%n+n)%n;
    static double Blend(double a,double b,double x)=>a+(b-a)*x;
    public static Look At(ConcertLook look,bool head,int slot,int count,int physical,int parity,int phrase,double localBeat,double elapsed,double progress,double bpm)
    {
        count=Math.Max(1,count);slot=Mod(slot,count);physical=Mod(physical,2);parity=Mod(parity,2);
        elapsed=Math.Max(0,elapsed);progress=Unit(progress);
        // Phrase subdivisions follow the beat grid, but use held looks and smooth crossfades.
        double beatsPerStep=Math.Max(2,Math.Ceiling(1.25*Math.Clamp(bpm,60,220)/60));
        double step=Math.Max(0,localBeat)/beatsPerStep;int k=(int)Math.Floor(step);double x=Ease((step-k)/.5);
        int motif=look switch{ConcertLook.ImpactFan=>0,ConcertLook.DropExchange=>1,ConcertLook.DropRelay=>2,ConcertLook.DropOrbit=>3,ConcertLook.DropSplit=>4,ConcertLook.DropCascade=>5,ConcertLook.DropAnswer=>6,ConcertLook.DropFanOut=>7,ConcertLook.Finale=>8,_=>9};
        (double level,double color) State(int s){
            int active=Mod(s+phrase,count),opposite=Mod(s+phrase+count/2,count);
            bool odd=Mod(s+phrase+parity,2)==0,group=Mod(s+phrase+physical,2)==0;
            if(head){return motif switch{
                0=>(.88,(double)physical),1=>(.78,1d-physical),2=>(.58,(double)physical),3=>(.94,(double)physical),4=>(group?.88:.50,(double)physical),5=>(.70,group?0:1),6=>(group?.91:.50,group?0:1),7=>(.86,1d-physical),8=>(.88,group?0:1),_=>(.60,(double)physical)};}
            return motif switch{
                0=>(.76+.18*(slot%2), (double)parity),
                1=>(odd?.94:.30,odd?0d:1d),
                2=>(slot==active?.98:slot==opposite?.70:.33,slot==active?0d:1d),
                3=>(.48+.38*(slot==active?1:0), (double)Mod(slot+phrase+s,2)),
                4=>(group?.92:.34,(double)physical),
                5=>(slot<=active?.93:.34,slot<=active?0d:1d),
                6=>(group?.40:.92,group?1d:0d),
                7=>(.30+.65*Ease(progress*2-slot/(double)count), (double)Mod(slot+phrase,2)),
                8=>(slot==active||slot==opposite?.97:.56,(double)Mod(slot+s,2)),
                _=>(.52,(double)parity)};
        }
        var previous=State(k-1);var current=State(k);double level=Blend(previous.level,current.level,x),mix=Blend(previous.color,current.color,x);
        // One isolated color/intensity accent at entry; no periodic white flash train.
        double accent=motif==0?1-Ease(elapsed/1.05):0;
        level=Math.Max(level,accent*(head?.84:.98));
        double angle=Math.Tau*Math.Max(0,localBeat)/8;
        double pan=motif switch{0=>.95*Math.Cos(angle/2),1=>.85*Math.Sin(angle/2),2=>.72*Math.Cos(angle),3=>.92*Math.Sin(angle),4=>.70*Math.Cos(angle/2),5=>.8*Math.Sin(angle/2),6=>.85*Math.Sin(angle/2),7=>-.65+1.55*Ease(progress),8=>.92*Math.Sin(angle/2),_=>.4*Math.Sin(angle/2)};
        double tilt=motif switch{0=>.42+.18*Math.Sin(angle/2),2=>.25+.32*Math.Cos(angle/2),3=>.68*Math.Cos(angle),5=>.45*Math.Sin(angle/2),7=>.15+.45*Ease(progress),_=>.36*Math.Cos(angle/2)};
        int ring=motif switch{0=>40,1=>50,2=>30,3=>70,4=>90,5=>120,6=>20,7=>140,8=>190,_=>0};
        return new(Unit(level),Unit(mix),accent,Math.Clamp(pan,-1,1),Math.Clamp(tilt,-1,1),ring);
    }
}
