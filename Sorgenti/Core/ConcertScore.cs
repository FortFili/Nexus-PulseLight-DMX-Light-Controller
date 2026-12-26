using System.Buffers.Binary;
namespace PulseLight.Core;

public enum ConcertLook { Dawn, Silk, Drift, CrossWash, SplitColors, TravelingWave, RisingFan, Tension, ImpactFan, DropExchange, DropOrbit, DropCascade, Release, Finale, DropRelay, DropSplit, DropAnswer, DropFanOut }
public sealed record ConcertCue(double Start,double End,MusicSection Section,ConcertLook Look,string ColorA,string ColorB,double Energy,int Phrase);
public sealed record ConcertSample(double Energy,double Bass,double Mid,double High,double Onset,double BassShare=0,double HighShare=0);

// A complete, immutable, time-addressable score. The audio is not retained.
public sealed class ConcertScore
{
    public const double Hop=.02;
    public double Duration{get;} public double Bpm{get;} public double BeatConfidence{get;}
    public IReadOnlyList<double> Beats{get;} public IReadOnlyList<ConcertCue> Cues{get;}
    readonly ConcertSample[] samples;
    readonly int[] firstInSection,lastInSection;
    ConcertScore(double duration,double bpm,double confidence,double[] beats,ConcertCue[] cues,ConcertSample[] frames){
        Duration=duration;Bpm=bpm;BeatConfidence=confidence;Beats=Array.AsReadOnly(beats);Cues=Array.AsReadOnly(cues);samples=frames;
        // Precompute contiguous section boundaries once. EditCue constructs a new score,
        // so the index is rebuilt automatically after every manual edit.
        firstInSection=new int[cues.Length];lastInSection=new int[cues.Length];
        for(int i=0;i<cues.Length;i++)firstInSection[i]=i>0&&cues[i-1].Section==cues[i].Section?firstInSection[i-1]:i;
        for(int i=cues.Length-1;i>=0;i--)lastInSection[i]=i+1<cues.Length&&cues[i+1].Section==cues[i].Section?lastInSection[i+1]:i;
    }
    public (int First,int Last) SectionSpan(int phrase)=>(firstInSection[phrase],lastInSection[phrase]);
    public bool IsDropStart(int phrase)=>Cues[phrase].Section==MusicSection.Drop &&
        (phrase==0||Cues[phrase-1].Section!=MusicSection.Drop||Cues[phrase].Look==ConcertLook.ImpactFan);
    public ConcertCue CueAt(double time){int lo=0,hi=Cues.Count-1;while(lo<hi){int m=(lo+hi+1)/2;if(Cues[m].Start<=time)lo=m;else hi=m-1;}return Cues[lo];}
    public int BeatIndex(double time){int lo=0,hi=Beats.Count;while(lo<hi){int m=(lo+hi)/2;if(Beats[m]<=time)lo=m+1;else hi=m;}return lo-1;}
    public double BeatPosition(double time){int i=BeatIndex(time);if(i<0)return (time-Beats[0])*Bpm/60;double period=i+1<Beats.Count?Beats[i+1]-Beats[i]:60/Bpm;return i+(i+1<Beats.Count?Math.Clamp((time-Beats[i])/Math.Max(.15,period),0,1):Math.Max(0,(time-Beats[i])/Math.Max(.15,period)));}
    public ConcertSample SampleAt(double time)=>samples[Math.Clamp((int)(time/Hop),0,samples.Length-1)];
    // Manual correction of a prepared cue, without re-reading the audio; the same beat grid is retained.
    public ConcertScore EditCue(int index,double start,MusicSection section,ConcertLook look,string colorA,string colorB){
        if(index<0||index>=Cues.Count||!double.IsFinite(start)||!Enum.IsDefined(section)||section==MusicSection.Listening||!Enum.IsDefined(look)||!EffectFavorite.ValidColor(colorA)||!EffectFavorite.ValidColor(colorB))throw new ArgumentException("Cue non valida");
        var cue=Cues[index];if(start<cue.Start-.001||start>=cue.End-.1)throw new ArgumentException("Posizione fuori dalla scena selezionata");
        var list=Cues.ToList();if(start>cue.Start+.1){list[index]=cue with{End=start};list.Insert(index+1,cue with{Start=start,Section=section,Look=look,ColorA=colorA,ColorB=colorB});}else list[index]=cue with{Section=section,Look=look,ColorA=colorA,ColorB=colorB};
        return new(Duration,Bpm,BeatConfidence,Beats.ToArray(),list.Select((c,i)=>c with{Phrase=i}).ToArray(),samples);
    }
    static double Quantile(IEnumerable<double> values,double q){var a=values.OrderBy(x=>x).ToArray();return a.Length==0?0:a[(int)((a.Length-1)*q)];}
    static double Unit(double v)=>Math.Clamp(v,0,1);
    public static ConcertScore Analyze(string id,byte[] pcm,int rate,IReadOnlyList<MusicSection> sections,CancellationToken ct=default,OfflineMusicMap? map=null){
        if(rate<8000||rate>48000||pcm.Length%2!=0||sections.Count==0)throw new InvalidDataException("Audio non valido per score");
        int hop=(int)Math.Round(rate*Hop), total=pcm.Length/2,n=(total+hop-1)/hop;double duration=(double)total/rate;
        if(n<250)throw new InvalidDataException("Audio non valido per score");
        var raw=new ConcertSample[n];double low=0,low2=0,prevE=0,prevB=0,prevH=0,baseOnset=0;
        double a=1-Math.Exp(-Math.Tau*150/rate),b=1-Math.Exp(-Math.Tau*2000/rate);
        for(int i=0;i<n;i++){if((i&127)==0)ct.ThrowIfCancellationRequested();int from=i*hop,to=Math.Min(total,from+hop);double e=0,l=0,m=0,h=0;
            for(int j=from;j<to;j++){double x=BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(j*2,2))/32768.0;low+=(x-low)*a;low2+=(x-low2)*b;e+=x*x;l+=low*low;m+=(low2-low)*(low2-low);h+=(x-low2)*(x-low2);}
            double rms=Math.Sqrt(e/(to-from)),bass=Math.Sqrt(l/(to-from)),mid=Math.Sqrt(m/(to-from)),high=Math.Sqrt(h/(to-from));
            double le=Math.Log(1+35*rms),lb=Math.Log(1+50*bass),lh=Math.Log(1+70*high);
            double novelty=Math.Max(0,le-prevE)*.35+Math.Max(0,lb-prevB)*.5+Math.Max(0,lh-prevH)*.15;prevE=le;prevB=lb;prevH=lh;baseOnset+=.04*(novelty-baseOnset);
            double power=Math.Max(1e-12,l+m+h);
            raw[i]=new(rms,bass,mid,high,Math.Max(0,novelty-baseOnset*.7),Unit(l/power),Unit(h/power));
        }
        double energyRef=Math.Max(.012,Quantile(raw.Select(x=>x.Energy),.92)),bassRef=Math.Max(.008,Quantile(raw.Select(x=>x.Bass),.92)),midRef=Math.Max(.008,Quantile(raw.Select(x=>x.Mid),.92)),highRef=Math.Max(.004,Quantile(raw.Select(x=>x.High),.92)),onRef=Math.Max(.08,Quantile(raw.Select(x=>x.Onset),.985));
        var onset=raw.Select(x=>Unit(x.Onset/onRef)).ToArray();double mean=onset.Average();var centered=onset.Select(x=>x-mean).ToArray();
        (int Lag,double Corr) Tempo(int from,int to,int prior){int bestLag=prior;double best=-1,bestCorr=0;for(int lag=15;lag<=43;lag++){double xy=0,xx=0,yy=0;for(int i=Math.Max(from+lag,lag);i<to;i++){double x=centered[i],y=centered[i-lag];xy+=x*y;xx+=x*x;yy+=y*y;}double corr=xy/Math.Max(1e-12,Math.Sqrt(xx*yy));double bpm=60/(Hop*lag);double score=corr*(.85+.15*Math.Exp(-Math.Pow(Math.Log(bpm/125),2)*3))-.04*Math.Abs(Math.Log((double)lag/prior));if(score>best){best=score;bestLag=lag;bestCorr=corr;}}return(bestLag,bestCorr);}
        var global=Tempo(0,n,25);int bestLag=global.Lag;double bestCorr=global.Corr;
        double period=bestLag*Hop,bpmEstimate=60/period,confidence=Unit(bestCorr);if(confidence<.08){period=.5;bpmEstimate=120;}
        // Fit a phase to the whole track, then follow nearby onsets with bounded local corrections.
        if(confidence<.08)bestLag=25;
        // Local tempo windows allow changes in DJ mixes while suppressing low-confidence jumps.
        int window=(int)(24/Hop),stride=(int)(8/Hop);var localPeriods=new List<double>();int priorLag=bestLag;for(int i=0;i<n;i+=stride){ct.ThrowIfCancellationRequested();var est=Tempo(Math.Max(0,i-window/2),Math.Min(n,i+window/2),priorLag);if(est.Corr>.13&&est.Lag>=15&&est.Lag<=43)priorLag=est.Lag;localPeriods.Add(priorLag*Hop);}
        double LocalPeriod(double t){double f=Math.Max(0,t/(stride*Hop));int i=Math.Clamp((int)f,0,localPeriods.Count-1);return localPeriods[i]+(localPeriods[Math.Min(i+1,localPeriods.Count-1)]-localPeriods[i])*(f-Math.Floor(f));}
        int phase=0;double phaseScore=-1;for(int p=0;p<bestLag;p++){double sum=0;int count=0;for(int i=p;i<n;i+=bestLag){double v=onset[i];if(i>0)v=Math.Max(v,onset[i-1]*.8);if(i+1<n)v=Math.Max(v,onset[i+1]*.8);sum+=v;count++;}if(sum/Math.Max(1,count)>phaseScore){phase=p;phaseScore=sum/Math.Max(1,count);}}
        var beats=new List<double>();double predicted=confidence>=.08?phase*Hop:0;while(predicted<duration){double localPeriod=confidence>=.08?LocalPeriod(predicted):period;int center=(int)Math.Round(predicted/Hop),radius=(int)Math.Round(localPeriod*.18/Hop),pick=Math.Clamp(center,0,n-1);double peak=-1;
            for(int i=Math.Max(0,center-radius);i<=Math.Min(n-1,center+radius);i++){double score=onset[i]-.10*Math.Abs(i-center)/Math.Max(1,radius);if(score>peak){peak=score;pick=i;}}
            double actual=confidence>=.08&&peak>.18?pick*Hop:predicted;actual=Math.Clamp(actual,0,duration);if(beats.Count==0||actual>beats[^1]+localPeriod*.55)beats.Add(actual);predicted+=localPeriod+Math.Clamp(actual-predicted,-localPeriod*.12,localPeriod*.12)*.55;}
        if(beats.Count==0)beats.Add(0);
        bool mapValid=map!=null&&map.Valid(duration);
        bool external=mapValid&&map!.Beats.Length>=3;
        bool externalDrops=mapValid&&map!.Schema>=2&&map.Drops.Any(t=>t>=2&&t<duration-.35);
        if(external){
            var grid=map!.Beats.Where(t=>t>=0&&t<duration).ToList();
            var intervals=grid.Zip(grid.Skip(1),(x,y)=>y-x).Where(x=>x>=.25&&x<=1.5).ToArray();
            if(grid.Count>=3&&intervals.Length>=grid.Count*.7){beats=grid;period=Quantile(intervals,.5);bpmEstimate=60/period;confidence=Math.Max(confidence,.45);}
        }
        var frames=raw.Select((x,i)=>new ConcertSample(Unit(x.Energy/energyRef),Unit(x.Bass/bassRef),Unit(x.Mid/midRef),Unit(x.High/highRef),onset[i],x.BassShare,x.HighShare)).ToArray();
        // Detect structural changes using context on both sides, not instantaneous volume.
        var prefix=new double[n+1];var bp=new double[n+1];var mp=new double[n+1];var hp=new double[n+1];var op=new double[n+1];var sp=new double[n+1];for(int i=0;i<n;i++){prefix[i+1]=prefix[i]+frames[i].Energy;bp[i+1]=bp[i]+frames[i].Bass;mp[i+1]=mp[i]+frames[i].Mid;hp[i+1]=hp[i]+frames[i].High;op[i+1]=op[i]+frames[i].Onset;sp[i+1]=sp[i]+frames[i].BassShare;}
        double Avg(double[] p,double start,double end){int l=Math.Clamp((int)(start/Hop),0,n-1),r=Math.Clamp((int)(end/Hop),l+1,n);return (p[r]-p[l])/(r-l);}
        var boundaries=new SortedDictionary<double,MusicSection>{{0,MusicSection.Intro}};double last=0;
        MusicSection SectionAt(double t)=>sections[Math.Clamp((int)t,0,sections.Count-1)];
        for(int i=0;i<beats.Count;i++){double t=beats[i];if(t<2||t>duration-1||t-last<1.6)continue;
            double before=Avg(prefix,t-2.5,t-.06),attack=Avg(prefix,t,t+.24),after=Avg(prefix,t,t+1.5),priorBass=Avg(bp,t-2.5,t-.06),attackBass=Avg(bp,t,t+.24),afterBass=Avg(bp,t,t+1.5);
            var next=SectionAt(t+.3);var prev=boundaries.Last().Value;
            double midBefore=Avg(mp,t-2.5,t-.06),midAfter=Avg(mp,t,t+1.5),highBefore=Avg(hp,t-2.5,t-.06),highAfter=Avg(hp,t,t+1.5);
            double onsetBefore=Avg(op,t-3,t-.06),onsetAfter=Avg(op,t,t+2);
            double novelty=.40*Math.Abs(after-before)+.30*Math.Abs(afterBass-priorBass)+.17*Math.Abs(midAfter-midBefore)+.13*Math.Abs(highAfter-highBefore);
            bool coarseDrop=next==MusicSection.Drop||SectionAt(t+1)==MusicSection.Drop;
            bool originalImpact=attack>.35&&attack>before*1.35+.08&&after>.30&&attackBass>priorBass*1.2+.06&&afterBass>priorBass*1.1;
            bool sustained=after>.25&&afterBass>.20&&afterBass>priorBass+.045&&(after>before+.045||onsetAfter>onsetBefore+.025);
            bool structural=novelty>.09&&sustained&&attackBass>priorBass+.04;
            bool candidate=coarseDrop&&after>.22&&afterBass>.16&&(novelty>.05||after>before+.025||onsetAfter>onsetBefore+.018);
            // Reject anticipatory false positives: a drop must have arrived, not merely be visible in the look-ahead.
            bool loud=after>.42||afterBass>.48;
            bool arrived=attack>before+.065||attackBass>priorBass+.085;
            // A spectral substitution can be a bass drop even when total RMS does not rise.
            bool bassSwitch=after>.25&&afterBass>.32&&attackBass>priorBass+.12&&afterBass>priorBass+.12&&Avg(sp,t,t+1.5)>.58&&Avg(sp,t,t+1.5)>Avg(sp,t-2.5,t-.06)+.30;
            bool impact=!externalDrops&&prev!=MusicSection.Drop&&loud&&arrived&&(originalImpact||structural||candidate||bassSwitch);
            if(impact){
                // The build-up is placed before the detected impact, never after it.
                double build=beats[Math.Max(0,i-8)];
                if(build>=last+1.6&&t-build>=1.6&&Avg(prefix,build,t)>.10&&before<attack*.80)boundaries[build]=MusicSection.Build;
                boundaries[t]=MusicSection.Drop;last=t;
            }else if(after<.10&&before>.22&&prev!=MusicSection.Break){boundaries[t]=MusicSection.Break;last=t;}
            else if(next!=prev&&next!=MusicSection.Drop&&SectionAt(t+1.5)==next&&(prev!=MusicSection.Drop||t-last>=period*8&&(after<before*.82||afterBass<priorBass*.80||after<.28))){
                boundaries[t]=next;last=t;
            }
        }
        if(externalDrops){
            // Refine boundaries using the measured arrival (not the first coarse one-second bucket).
            foreach(double arrival in map!.Drops){
                if(arrival<2||arrival>=duration-.35)continue;
                double sustainEnd=Math.Min(duration,arrival+Math.Max(2,period*4));
                foreach(var k in boundaries.Keys.Where(k=>k>=arrival-.35&&k<sustainEnd).ToArray())boundaries.Remove(k);
                var earlier=boundaries.Keys.LastOrDefault(k=>k<arrival);
                double build=Math.Max(earlier,arrival-period*8);
                if(arrival-build>=period*3&&Avg(prefix,build,arrival)>.07&&Avg(bp,arrival,arrival+1.5)>Avg(bp,build,arrival)*1.12){
                    if(build>earlier+.2)boundaries[build]=MusicSection.Build;
                    else if(earlier>0)boundaries[earlier]=MusicSection.Build;
                }
                boundaries[arrival]=MusicSection.Drop;
                // End of drop: use a persistent musical release, not every weak beat.
                foreach(double t in map.Boundaries.Where(t=>t>=sustainEnd&&t<duration-1)){
                    if(map.Drops.Any(d=>d>arrival&&d<=t))break;
                    double prior=Avg(bp,t-2,t-.04),after=Avg(bp,t,t+1.5);
                    if(after<prior*.65&&Avg(prefix,t,t+1.5)<Avg(prefix,t-2,t-.04)*.83){boundaries[t]=Avg(prefix,t,t+1.5)<.12?MusicSection.Break:MusicSection.Groove;break;}
                }
            }
        }
        // Split each structural segment into phrases, choosing different looks for repeated drops.
        var marks=boundaries.ToArray();var cues=new List<ConcertCue>();int phrase=0,drop=0;uint seed=2166136261;foreach(char ch in id)seed=unchecked((seed^ch)*16777619);
        string[][] palettes=[["#F6CB86","#A53A32"],["#FF2600","#FFBD32"],["#9E24FF","#F6D0FF"],["#A41155","#FFB6A1"],["#FF7500","#6928FF"],["#267CBA","#FFFFFF"]];
        string[][] dropPalettes=[["#FF0000","#FFFFFF"],["#FFB000","#7000FF"],["#FFB8CD","#FF0055"],["#FFFFFF","#FF8A1C"],["#FF3000","#AD48E9"],["#AE00FF","#F7D000"]];
        for(int s=0;s<marks.Length;s++){double start=marks[s].Key,end=s+1<marks.Length?marks[s+1].Key:duration;var section=marks[s].Value;if(section==MusicSection.Drop)drop++;
            for(double p=start;p<end-.001;){int bi=beats.BinarySearch(p);if(bi<0)bi=~bi;int endBeat=bi+(section==MusicSection.Drop?4:section==MusicSection.Build?8:16);double q=Math.Min(end,endBeat<beats.Count?beats[endBeat]:end);if(q<=p+.001)q=end;if(end-q<period*2)q=end;int k=phrase++;double power=Avg(prefix,p,q);double half=(p+q)/2;
                var features=new PhraseFeatures(power,Avg(bp,p,q),Avg(mp,p,q),Avg(hp,p,q),Avg(op,p,q),Math.Max(0,Avg(prefix,half,q)-Avg(prefix,p,half)));
                var look=PhraseDirector.Choose(section,features,k,section==MusicSection.Drop&&p==start,cues.TakeLast(3).Reverse().Select(c=>c.Look).ToArray(),seed);
                var bank=section==MusicSection.Drop?dropPalettes:palettes;var colors=bank[(int)((seed+(uint)(k+drop))%(uint)bank.Length)];cues.Add(new(p,q,section,look,colors[0],colors[1],power,k));p=q;}
        }
        return new(duration,bpmEstimate,confidence,beats.ToArray(),cues.ToArray(),frames);
    }
    static double Smooth(double x){x=Unit(x);return x*x*(3-2*x);}
    static string Mix(string a,string b,double t){t=Unit(t);int x=Convert.ToInt32(a[1..],16),y=Convert.ToInt32(b[1..],16);int C(int s)=>(int)Math.Round(((x>>s)&255)*(1-t)+((y>>s)&255)*t);return $"#{C(16):X2}{C(8):X2}{C(0):X2}";}
    public void Render(IList<Fixture> fixtures,double time,MusicSettings cfg,bool move,bool alternate,bool mirrorTilt,IEnumerable<Scene> scenes,Fixture[]? orderedPars=null){
        time=Math.Clamp(time,0,Math.Max(0,Duration-.001));var cue=CueAt(time);double beat=BeatPosition(time),local=(beat-BeatPosition(cue.Start))*ShowPace.Factor(cfg,cue.Section),progress=Unit((time-cue.Start)/Math.Max(.1,cue.End-cue.Start));var sample=SampleAt(time);
        // Continuous, bounded lighting envelopes; no hardware strobe or laser. Motion is slow and separately armed.
        double pulse=.5+.5*Math.Cos(Math.Tau*local/2),wide=.5+.5*Math.Cos(Math.Tau*local/8),signWave=Math.Sin(Math.Tau*local/16);
        string a=cfg.CustomPalette?cfg.ColorA:cue.ColorA,b=cfg.CustomPalette?cfg.ColorB:cue.ColorB;
        var saved=scenes.FirstOrDefault(x=>x.Id==cfg.SceneFor(cue.Section));var pars=orderedPars??fixtures.Where(x=>!x.Moving).OrderBy(x=>x.Id).ToArray();
        int parCount=Math.Max(1,Math.Max(pars.Length,pars.Select(x=>x.PhraseSlot+1).DefaultIfEmpty(0).Max()));
        double style=cfg.Style switch{MusicStyle.Chill=>.60,MusicStyle.Cinematic=>.80,_=>1};
        var artisticBanks=RigGroups.Banks(fixtures.Where(f=>f.Role!=FixtureRole.Disabled&&f.MusicGain>0),alternate);
        bool thirdBank=artisticBanks.Contains(2);
        foreach(var f in fixtures){bool head=f.Moving;int group=RigGroups.Phase(f,alternate),parity=RigGroups.Phase(f,true),index=Array.IndexOf(pars,f);double direction=group==0?1:-1;
            int slot=FixtureRouting.Slot(f,head?f.Id-1:index);
            double phraseBeat=Math.Max(0,local), twoBeat=phraseBeat/2, cycle=Math.Floor(twoBeat), phase=twoBeat-cycle;
            // Fade each accent across two beats; no hardware strobe or repeated full-dark/full-bright flashes.
            double exchange=Smooth(Math.Min(1,phase*3)), parityTarget=((int)cycle+parity)%2==0?1:0;
            double alternating=(1-parityTarget)+(2*parityTarget-1)*exchange;
            int activeSlot=(int)cycle%parCount;
            double relay=0;
            int mySlot=slot%parCount,previousSlot=((int)cycle+parCount-1)%parCount;
            relay=mySlot==activeSlot?exchange:mySlot==previousSlot?1-exchange:0;
            double contrast=.15+.85*alternating;
            int artBank=RigGroups.Bank(f,alternate);
            double artMix=artBank==2?.5:group;
            double mix=artMix,level=.4,pan=0,tilt=0;int ring=0;
            double groupWave=thirdBank?.5+.5*Math.Cos(Math.Tau*(local/8+Math.Max(0,Array.IndexOf(artisticBanks,artBank))/(double)Math.Max(1,artisticBanks.Length))):group==0?wide:1-wide,oddWave=parity==0?pulse:1-pulse;
            switch(cue.Look){
                case ConcertLook.Dawn:level=.10+.32*Smooth(progress);mix=progress*.4;pan=.28*signWave;tilt=.20;break;
                case ConcertLook.Silk:level=.20+.22*wide;mix=.5+.5*Math.Sin(local*.23+group);pan=.4*signWave;tilt=.2*Math.Cos(local*.2);break;
                case ConcertLook.Drift:level=.30+.24*groupWave;mix=wide;pan=.5*signWave;tilt=.35*Math.Cos(local*.2);break;
                case ConcertLook.CrossWash:level=.22+.53*groupWave;mix=artMix;pan=.6*signWave;tilt=.25;break;
                case ConcertLook.SplitColors:level=.27+.44*oddWave;mix=parity;pan=.55*signWave;tilt=.30*Math.Cos(local*.22);break;
                case ConcertLook.TravelingWave:level=.18+.65*(.5+.5*Math.Cos(local*Math.PI/4-index*1.1));mix=artMix;pan=.65*signWave;tilt=.4*Math.Cos(local*.25);break;
                case ConcertLook.RisingFan:level=.15+.70*Smooth(progress);mix=progress;pan=.2+.75*Smooth(progress);tilt=-.5+progress;break;
                case ConcertLook.Tension:level=.16+.62*progress*(.55+.45*groupWave);mix=artMix;pan=.9*progress;tilt=.45*progress;break;
                case ConcertLook.ImpactFan:level=head?.87:.50+.50*Math.Exp(-Math.Max(0,time-cue.Start)/.85);mix=head?artMix:parity;pan=.9*Math.Cos(local*Math.PI/8);tilt=.35+.2*Math.Sin(local*.3);ring=40;break;
                case ConcertLook.DropExchange:level=head?.52+.30*groupWave:.16+.79*contrast;mix=head?artMix:alternating;pan=.9*signWave;tilt=.45*Math.Cos(local*.25);ring=50;break;
                case ConcertLook.DropOrbit:level=head?.86:.22+.65*groupWave;mix=head?artMix:.5+.5*Math.Sin(local*.7+slot*1.2);pan=.85*signWave;tilt=.65*Math.Cos(local*Math.PI/8);ring=70;break;
                case ConcertLook.DropCascade:level=head?.75:.13+.79*Smooth(.5+.5*Math.Cos(local*Math.PI/3-slot*1.2));mix=(slot+(int)cycle)%2;pan=.85*Math.Cos(local*Math.PI/8);tilt=.55*signWave;ring=30;break;
                case ConcertLook.DropRelay:level=head?.55+.30*wide:.20+.70*relay;mix=head?1-artMix:(slot+(int)cycle)%2;pan=.7*signWave;tilt=.45;ring=30;break;
                case ConcertLook.DropSplit:level=head?.82:.28+.62*groupWave;mix=head?artMix:parity;pan=.8*Math.Cos(local*Math.PI/8);tilt=.6*signWave;ring=50;break;
                case ConcertLook.DropAnswer:level=head?.35+.50*wide:.27+.65*(1-wide)*(.55+.45*groupWave);mix=head?artMix:1-parity;pan=.9*signWave;tilt=.4*Math.Cos(local*.35);ring=20;break;
                case ConcertLook.DropFanOut:level=head?.80:.18+.75*Smooth(progress*2-slot*.12+.35);mix=slot%2;pan=.9*(2*progress-1);tilt=.4;ring=40;break;
                case ConcertLook.Finale:level=.50+.45*groupWave;mix=parity;pan=.85*signWave;tilt=.5*Math.Cos(local*.23);ring=50;break;
                case ConcertLook.Release:level=.09+.20*wide;mix=.65;pan=.25*signWave;tilt=.20;break;
            }
            // Festival is a separate spatial composition grammar, not just another palette.
            bool festival=cfg.Style==MusicStyle.Festival&&cue.Section==MusicSection.Drop;
            double whiteAccent=0;
            if(festival){var look=FestivalLook.At(cue.Look,head,slot,parCount,RigGroups.Phase(f,false),parity,cue.Phrase,phraseBeat,time-cue.Start,progress,Bpm);
                level=look.Level;mix=look.Mix;whiteAccent=look.WhiteAccent;pan=look.Pan;tilt=look.Tilt;ring=look.Ring;}
            // Fade in/out of phrase; attack envelope reflects actual audio, normalized per track.
            if(cfg.Style==MusicStyle.Chill){level=.55*level+.22*wide;mix=.65*mix+.35*wide;pan*=.55;tilt*=.55;ring=0;}
            else if(cfg.Style==MusicStyle.Cinematic){level=head?.60*level+.30:level*.82+.10;pan*=.75;tilt*=.75;}
            // Separate accents for bass-driven PAR groups and sustained melody on heads.
            double band=head?(.65*sample.Mid+.35*sample.High):(.70*sample.Bass+.30*sample.Energy);
            double env=.55+.30*Math.Sqrt(sample.Energy)+.15*Math.Sqrt(band);double silence=Smooth(sample.Energy/.045);double edge=.72+.28*Smooth((time-cue.Start)/.32);
            double roleBand=f.Role switch {FixtureRole.Bass=>sample.Bass,FixtureRole.Melody=>sample.Mid,FixtureRole.Detail=>sample.High,FixtureRole.Accent=>sample.Onset,FixtureRole.Wash=>sample.Energy,_=>band};
            if(f.Role!=FixtureRole.Independent)env=.45+.55*Math.Sqrt(roleBand);
            if(festival){env=.80+.20*Math.Sqrt(roleBand);edge=.92+.08*Smooth((time-cue.Start)/.32);}
            if(f.Role==FixtureRole.Wash)level=.4+.4*wide;
            if(f.Role==FixtureRole.Accent&&!head){level*=.55+.45*wide;}
            if(cue.Section==MusicSection.Drop&&cfg.Style!=MusicStyle.Chill&&f.Role!=FixtureRole.Wash){
                // A phrase-level accent, held and released smoothly; never a rapid on/off pulse train.
                double impact=1-Smooth(Math.Max(0,time-cue.Start)/.85);
                if(cue.Look==ConcertLook.ImpactFan){level=Math.Max(level,(head?.78:.90)*impact);edge=1;env=Math.Max(env,.82);}
                else if(!festival&&!head&&(cue.Look is ConcertLook.DropRelay or ConcertLook.DropCascade)){level=Math.Max(.16,level);}
            }
            // Anticipatory stage reset: use the already analyzed next cue, never a live guess.
            if(cfg.Style==MusicStyle.Festival&&cue.Section!=MusicSection.Drop&&cue.Phrase+1<Cues.Count&&Cues[cue.Phrase+1].Look==ConcertLook.ImpactFan){
                double remain=cue.End-time;
                if(remain<1.6){double pull=Smooth(1-remain/1.6);level*=1-.66*pull;mix=Unit(mix*(1-pull)+parity*pull);if(head){pan*=1-pull;tilt*=1-pull;}}
            }
            (level,mix)=ZoneComposer.Apply(f.Zone,level,mix,local,slot,group,sample);
            if(f.Role==FixtureRole.Disabled)level=0;
            if(f.ColorShift!=0)mix=.5+.5*Math.Cos(Math.PI*mix+Math.Tau*f.ColorShift/6);
            var state=saved?.States.FirstOrDefault(x=>x.Id==f.Id);string color=state!=null&&EffectFavorite.ValidColor(state.Color)?state.Color:Mix(a,b,mix);if(festival&&saved==null&&whiteAccent>0)color=Mix(color,"#FFFFFF",whiteAccent*.8);f.SetColor(color);double personal=state==null?1:Math.Clamp(state.Intensity/100.0,0,1);f.Intensity=(int)Math.Round(Math.Clamp(cfg.Intensity,0,100)*Unit(level*env*edge*silence*style*personal*Math.Clamp(f.MusicGain/100.0,0,1)));
            if(head){f.White=0;f.Ring=cfg.Rings&&f.Intensity>0?ring:0;f.RingSpeed=45;
                if(move&&f.Role!=FixtureRole.Disabled){
                    if(cfg.MotionPace!=100){double pace=cfg.MotionPace/100.0;double angle=local*Math.Tau/16;double adjusted=angle*pace;
                        double delta=Math.Sin(adjusted)-Math.Sin(angle),vertical=Math.Cos(adjusted)-Math.Cos(angle);
                        pan=Math.Clamp(pan+.35*delta,-1,1);tilt=Math.Clamp(tilt+.22*vertical,-1,1);}
                    double amp=Math.Clamp(cfg.MotionRange,0,20)*style*Math.Clamp(f.ShowMotionGain,0,100)/100.0;int targetPan=(int)Math.Round(Math.Clamp(f.ShowPanCenter+direction*amp*pan,0,100)),targetTilt=(int)Math.Round(Math.Clamp(f.ShowTiltCenter+(mirrorTilt?direction:1)*amp*tilt,0,100));f.Pan+=Math.Clamp(targetPan-f.Pan,-1,1);f.Tilt+=Math.Clamp(targetTilt-f.Tilt,-1,1);f.MoveSpeed=255-(int)Math.Round(cfg.MotionVelocity*2.55);}}
        }
    }
}
