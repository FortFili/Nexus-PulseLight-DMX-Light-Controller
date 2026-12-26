namespace PulseLight.Core;

public enum StrobeKind { Suspense, Impact, Phrase, DropSequence, DropBurst }
public enum StrobeTarget { Spatial, Par, Heads, Selection, AllLed, Group, Hybrid }
public enum StrobeColor { Scene, White }
public readonly record struct StrobeCue(double Start,double End,StrobeKind Kind,int Phrase);
public readonly record struct StrobeOptions(bool Enabled,int Level,int Speed,StrobeTarget Target,StrobeColor Color,bool HeadsConfirmed,int[]? Ids=null);
public readonly record struct StrobeValue(int Level,int Speed,bool White);

// A separate cue track: the fixture generates the strobe, not the USB refresh loop.
public sealed class StrobeTrack
{
    public IReadOnlyList<StrobeCue> Cues { get; }
    StrobeTrack(IEnumerable<StrobeCue> cues){Cues=Array.AsReadOnly(cues.OrderBy(c=>c.Start).ToArray());}
    // A one-second absolute ceiling already existed at the slowest allowed tempo.
    // Do not increase the calibrated shutter command, target count or cue count.
    public const double MaxAutomaticSeconds = 1.0;
    public static double DropDuration(StrobeKind kind,double beat,double energy){
        double b=double.IsFinite(beat)?Math.Clamp(beat,.30,1):.5;
        double e=double.IsFinite(energy)?Math.Clamp(energy,0,1):0;
        return kind switch{
            StrobeKind.Impact=>Math.Min(MaxAutomaticSeconds,Math.Max(b*(.6+.4*e),.85+.15*e)),
            StrobeKind.Phrase=>Math.Min(MaxAutomaticSeconds,Math.Max(b*(.4+.4*e),.65+.20*e)),
            _=>b*(.65+.35*e)};
    }
    public static StrobeTrack Compose(ConcertScore score)
    {
        var cues=new List<StrobeCue>();
        double beat=60/Math.Clamp(score.Bpm,60,200);
        void Add(double start,double end,StrobeKind kind,int phrase){
            if(!double.IsFinite(start)||!double.IsFinite(end)||start<0||end>score.Duration||end-start<.12)return;
            if(cues.Any(x=>x.Start<end&&x.End>start))return;
            cues.Add(new(start,end,kind,phrase));
        }
        for(int i=0;i<score.Cues.Count;i++){
            var c=score.Cues[i];var prev=i>0?score.Cues[i-1]:null;
            if(score.IsDropStart(i)){
                // The last beat of a build is a tension cue; the downbeat is a distinct impact.
                if(prev!=null&&prev.Section is MusicSection.Build or MusicSection.Break or MusicSection.Groove){
                    var last=score.Beats.LastOrDefault(t=>t>=prev.Start&&t<c.Start-.22,c.Start-beat);
                    double end=c.Start-.10;double length=beat*(.65+.35*Math.Clamp(prev.Energy,0,1));
                    Add(Math.Max(Math.Max(prev.Start,last),end-length),end,StrobeKind.Suspense,c.Phrase);
                }
                Add(c.Start,Math.Min(c.End,c.Start+DropDuration(StrobeKind.Impact,beat,c.Energy)),StrobeKind.Impact,c.Phrase);
            }else if(c.Section==MusicSection.Drop&&prev?.Section==MusicSection.Drop&&c.Phrase%2==0&&c.Energy>=.45){
                double originalLength=Math.Min(c.End-c.Start,beat*(.4+.4*Math.Clamp(c.Energy,0,1)));
                double length=Math.Min(c.End-c.Start,DropDuration(StrobeKind.Phrase,beat,c.Energy));
                double maxStart=Math.Min(c.End-originalLength,c.Start+beat);
                double attackScore(double t){var s=score.SampleAt(t);var ahead=score.SampleAt(t+.04);return Math.Max(s.Onset,ahead.Onset)*.75+.25*Math.Max(0,ahead.Bass-score.SampleAt(Math.Max(0,t-.10)).Bass);}
                double start=c.Start,best=attackScore(start);
                foreach(double t in score.Beats.Where(t=>t>=c.Start&&t<=maxStart)){
                    double value=attackScore(t);if(value>best+.06){best=value;start=t;}
                }
                Add(start,Math.Min(c.End,start+length),StrobeKind.Phrase,c.Phrase);
            }
        }
        return new(cues);
    }
    // 2.2.4 - drop MOLTO piu intensi e rampa di strobo nella costruzione.
    // Il burst resta al massimo 1 s e lo shutter e' sempre rilasciato tra due burst, ma la pausa passa da 0,45 s a 0,16 s
    // e l'intero drop (non una sola frase ogni tanto) viene coperto da burst agganciati ai beat.
    // Frequenza (CH5), livello e armo restano quelli scelti dall'utente (CH5 dei drop: StrobeDropSpeed).
    public const double BurstRestSeconds = .16;
    public const double DenseDropEnergy = .60, MediumDropEnergy = .35;
    public const int BuildRampBeats = 8;
    static double AttackScore(ConcertScore score,double t){var s=score.SampleAt(t);var ahead=score.SampleAt(t+.04);return Math.Max(s.Onset,ahead.Onset)*.75+.25*Math.Max(0,ahead.Bass-score.SampleAt(Math.Max(0,t-.10)).Bass);}
    static double SnapToBeat(ConcertScore score,double t,double window){
        foreach(double b in score.Beats){if(b<t-1e-9)continue;return b-t<=window?b:t;}
        return t;
    }
    // Rampa di tensione: un lampo a ogni beat negli ultimi 8 beat della costruzione che precede un drop.
    static void AddBuildRamps(ConcertScore score,List<StrobeCue> result,double beat){
        for(int i=1;i<score.Cues.Count;i++){
            var c=score.Cues[i];var prev=score.Cues[i-1];
            if(c.Section!=MusicSection.Drop||prev.Section!=MusicSection.Build||prev.Energy<.20)continue;
            double windowStart=Math.Max(prev.Start,c.Start-BuildRampBeats*beat),windowEnd=c.Start-.10;
            // Il Suspense della partitura normale occupa gia l'ultimo beat: la rampa si ferma prima.
            var existing=result.Where(x=>x.Kind==StrobeKind.Suspense&&x.Start>=prev.Start&&x.End<=c.Start).ToArray();
            if(existing.Length>0)windowEnd=Math.Min(windowEnd,existing.Min(x=>x.Start)-BurstRestSeconds);
            foreach(double b in score.Beats.Where(t=>t>=windowStart&&t<windowEnd)){
                double end=Math.Min(windowEnd,b+Math.Max(.14,beat-BurstRestSeconds));
                if(end-b<.12||end>score.Duration)continue;
                if(result.Any(x=>x.Start<end+BurstRestSeconds&&x.End>b-BurstRestSeconds))continue;
                result.Add(new(b,end,StrobeKind.Suspense,c.Phrase));
            }
        }
    }
    public static StrobeTrack ComposeBursts(ConcertScore score,bool buildRamp=true){
        var baseline=Compose(score);
        // Suspense e Impact restano quelli della partitura normale; gli accenti di frase sparsi sono sostituiti dai burst.
        var result=baseline.Cues.Where(c=>c.Kind!=StrobeKind.Phrase).ToList();
        double beat=60/Math.Clamp(score.Bpm,60,200);
        if(buildRamp)AddBuildRamps(score,result,beat);
        for(int i=0;i<score.Cues.Count;i++){
            var c=score.Cues[i];
            if(c.Section!=MusicSection.Drop)continue;
            bool dense=c.Energy>=DenseDropEnergy;
            double rest=dense?BurstRestSeconds:Math.Max(BurstRestSeconds,beat*(c.Energy>=MediumDropEnergy?1.2:2));
            double maxLength=dense?MaxAutomaticSeconds:Math.Min(MaxAutomaticSeconds,beat*(c.Energy>=MediumDropEnergy?2:1));
            // Nella prima frase del drop l'impatto d'ingresso viene prima; i burst partono dopo la sua pausa.
            double t=c.Start;
            foreach(var x in result.Where(x=>x.Kind==StrobeKind.Impact&&x.Start>=c.Start-.01&&x.Start<c.End))t=Math.Max(t,x.End+rest);
            int guard=0;
            while(t<c.End-.30&&guard++<64){
                double start=SnapToBeat(score,t,.25);
                if(start>=c.End-.30)break;
                double end=Math.Min(c.End,start+maxLength);
                if(!double.IsFinite(start)||!double.IsFinite(end)||end-start<.30||end>score.Duration)break;
                var clash=result.Where(x=>x.Start<end+rest&&x.End>start-rest).ToArray();
                if(clash.Length>0){t=Math.Max(t+.05,clash.Max(x=>x.End)+rest);continue;}
                result.Add(new(start,end,StrobeKind.DropBurst,c.Phrase));
                t=end+rest;
            }
        }
        // 2.2.4: pausa minima uniforme: un Suspense troppo vicino al cue successivo (es. all'impatto del drop) viene accorciato.
        result=result.OrderBy(c=>c.Start).ToList();
        for(int k=0;k+1<result.Count;k++){
            var cur=result[k];var nxt=result[k+1];
            if(nxt.Start-cur.End>=BurstRestSeconds-1e-9)continue;
            double newEnd=nxt.Start-BurstRestSeconds;
            if(cur.Kind==StrobeKind.Suspense||nxt.Kind==StrobeKind.Impact){
                double minimum=cur.Kind==StrobeKind.DropBurst?.30:.12;
                if(newEnd-cur.Start>=minimum)result[k]=cur with{End=newEnd};
                else{result.RemoveAt(k);k--;}
            }
        }
        return new(result);
    }
    // Instradamento dei burst: tutto il banco fisico A/B (PAR e, se confermate, teste dello stesso banco) lampeggia insieme,
    // il banco cambia a ogni burst. I target espliciti (Selection/Group/Heads/Par/AllLed) mantengono il loro significato.
    public const double BothBanksEnergy = .80;
    public Dictionary<int,StrobeValue> BurstCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue,double energy=0){
        if(cue.Kind!=StrobeKind.DropBurst)return new();
        var rig=fixtures.ToArray();
        var asPhrase=cue with{Kind=StrobeKind.Phrase};
        if(options.Target!=StrobeTarget.Spatial)return Commands(rig,options,master,asPhrase);
        int ordinal=0;bool found=false;
        foreach(var item in Cues){if(item==cue){found=true;break;}if(item.Kind==StrobeKind.DropBurst)ordinal++;}
        if(!found)return new();
        int bank=ordinal%2;
        var usable=rig.Where(f=>f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&(!f.Moving||options.HeadsConfirmed)).ToArray();
        var ids=usable.Where(f=>RigGroups.Phase(f)==bank).Select(f=>f.Id).ToArray();
        // Energia massima: tutto il palco insieme (PAR e, se confermate, teste) invece del solo banco di turno.
        if(energy>=BothBanksEnergy)ids=usable.Select(f=>f.Id).ToArray();
        if(ids.Length==0)ids=usable.Where(f=>!f.Moving).Select(f=>f.Id).ToArray();
        if(ids.Length==0)return new();
        return Commands(rig,options with{Target=StrobeTarget.Selection,Ids=ids},master,asPhrase);
    }
    // Optional full-section arrangement. The hardware shutter is released between
    // accents; a long drop never becomes a single continuous shutter command.
    public const double ExtendedRestSeconds = 3.0;
    public static StrobeTrack ComposeExtended(ConcertScore score){
        var baseline=Compose(score);var result=baseline.Cues.ToList();int eligible=0;
        for(int i=0;i<score.Cues.Count;){
            if(score.Cues[i].Section!=MusicSection.Drop){i++;continue;}
            int first=i;while(i<score.Cues.Count&&score.Cues[i].Section==MusicSection.Drop)i++;
            var start=score.Cues[first].Start;var end=score.Cues[i-1].End;
            double energy=score.Cues.Skip(first).Take(i-first).Sum(c=>Math.Clamp(c.Energy,0,1)*(c.End-c.Start))/Math.Max(.001,end-start);
            if(end-start<8||energy<.55)continue;
            if(eligible++%2!=0)continue; // contrast: not every energetic drop
            var extended=new List<StrobeCue>();double next=start;
            while(next+.65<=end){
                double at=extended.Count==0?start:score.Beats.FirstOrDefault(b=>b>=next&&b+.65<=end,double.NaN);
                if(!double.IsFinite(at))break;
                var section=score.CueAt(at);double length=Math.Min(end-at,Math.Min(.85,DropDuration(StrobeKind.Phrase,60/Math.Clamp(score.Bpm,60,200),section.Energy)));
                if(length<.65-1e-8)break;
                extended.Add(new(at,at+length,StrobeKind.DropSequence,section.Phrase));
                next=at+length+ExtendedRestSeconds;
            }
            if(extended.Count<3)continue;
            // Remove baseline cues in this drop and any adjacent cue that would
            // violate the rest interval, including a pre-drop suspense accent.
            result.RemoveAll(c=>c.Start<end&&c.End>start||extended.Any(x=>c.Start<x.End+ExtendedRestSeconds&&c.End>x.Start-ExtendedRestSeconds));
            result.AddRange(extended);
        }
        return new(result);
    }
    public Dictionary<int,StrobeValue> DropSequenceCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue){
        if(cue.Kind!=StrobeKind.DropSequence)return new();
        int ordinal=-1;for(int i=0;i<Cues.Count;i++)if(Cues[i]==cue){ordinal=Cues.Take(i).Count(x=>x.Kind==StrobeKind.DropSequence);break;}
        if(ordinal<0)return new();
        var rig=fixtures.ToArray();
        // Explicit target/selection is retained. Spatial chooses physical A/B PAR banks.
        var scoped=options.Target==StrobeTarget.Spatial?options with{Target=StrobeTarget.Par}:options;
        var candidates=Commands(rig,scoped,master,cue with{Kind=StrobeKind.Phrase});
        var all=rig.Where(f=>candidates.ContainsKey(f.Id)).OrderBy(f=>f.Id).ToArray();
        if(all.Length==0)return new();
        var bank=all.Where(f=>RigGroups.Phase(f)==ordinal%2).ToArray();if(bank.Length==0)bank=all;
        int id=bank[(ordinal/2)%bank.Length].Id;
        return new Dictionary<int,StrobeValue>{{id,candidates[id]}};
    }
    public bool FreeBetween(double start,double end){
        int lo=0,hi=Cues.Count;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(Cues[mid].End<=start)lo=mid+1;else hi=mid;
        }
        return lo==Cues.Count||Cues[lo].Start>=end;
    }
    public StrobeCue? At(double time){
        if(!double.IsFinite(time))return null;
        int lo=0,hi=Cues.Count-1,best=-1;
        while(lo<=hi){int m=(lo+hi)/2;if(Cues[m].Start<=time){best=m;lo=m+1;}else hi=m-1;}
        return best>=0&&time<Cues[best].End?Cues[best]:null;
    }
    // Spatial phrase routing uses the ordinal of already planned phrase accents,
    // not the musical phrase parity (which is always even in Compose).
    // The existing time window and level stay unchanged; at most one fixture is addressed.
    public Dictionary<int,StrobeValue> SpatialPhraseCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue){
        if(cue.Kind!=StrobeKind.Phrase||options.Target!=StrobeTarget.Spatial)return Commands(fixtures,options,master,cue);
        var rig=fixtures.ToArray();int ordinal=0;bool found=false;
        foreach(var item in Cues){if(item==cue){found=true;break;}if(item.Kind==StrobeKind.Phrase)ordinal++;}
        if(!found)return new();
        var result=Commands(rig,options,master,cue with{Phrase=ordinal});
        var bank=rig.Where(f=>result.ContainsKey(f.Id)).OrderBy(f=>f.Id).ToArray();
        if(bank.Length<=1)return result;
        int chosen=bank[(ordinal/2)%bank.Length].Id;
        foreach(int id in result.Keys.Where(id=>id!=chosen).ToArray())result.Remove(id);
        return result;
    }
    // Route existing automatic accents across the configured physical banks A/B.
    // Never create another shutter event, extend one, or increase the previous
    // simultaneous target count. Manual/group/selection routing remains explicit.
    public Dictionary<int,StrobeValue> PhysicalGroupCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue){
        var rig=fixtures.ToArray();
        if(options.Target!=StrobeTarget.Spatial)return Commands(rig,options,master,cue);
        int ordinal=-1;
        for(int i=0;i<Cues.Count;i++)if(Cues[i]==cue){ordinal=i;break;}
        if(ordinal<0)return new();
        var previous=cue.Kind==StrobeKind.Phrase?SpatialPhraseCommands(rig,options,master,cue):Commands(rig,options,master,cue);
        if(previous.Count==0)return previous;
        // Confirmed moving-head impact retains its existing target set.
        if(cue.Kind==StrobeKind.Impact&&options.HeadsConfirmed)return previous;
        int bank=ordinal%2;
        var targets=rig.Where(f=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&RigGroups.Phase(f)==bank).OrderBy(f=>f.Id).ToArray();
        if(targets.Length==0)return new();
        int limit=Math.Min(previous.Count,targets.Length);
        var ids=Enumerable.Range(0,limit).Select(i=>targets[(ordinal/2+i)%targets.Length].Id).ToArray();
        return Commands(rig,options with{Target=StrobeTarget.Selection,Ids=ids},master,cue);
    }
    // Hybrid only changes routing of already planned cues. No new shutter timings.
    public Dictionary<int,StrobeValue> HybridCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue){
        if(!Cues.Contains(cue))return new();
        var rig=fixtures.ToArray();
        if(cue.Kind==StrobeKind.Impact)return Commands(rig,options with{Target=StrobeTarget.AllLed},master,cue);
        if(cue.Kind==StrobeKind.DropBurst)return BurstCommands(rig,options with{Target=StrobeTarget.Spatial},master,cue);
        if(cue.Kind==StrobeKind.DropSequence)return DropSequenceCommands(rig,options with{Target=StrobeTarget.AllLed},master,cue);
        return PhysicalGroupCommands(rig,options with{Target=StrobeTarget.Spatial},master,cue);
    }
    // Select a subset of the existing Hybrid routing; never create a cue or
    // increase its target count, shutter value, brightness or duration.
    public Dictionary<int,StrobeValue> ArtisticHybridCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue cue,ConcertScore score){
        var rig=fixtures.ToArray();var original=HybridCommands(rig,options,master,cue);
        if(original.Count<=1)return original;
        int ordinal=-1;for(int i=0;i<Cues.Count;i++)if(Cues[i]==cue){ordinal=i;break;}
        if(ordinal<0)return new();
        var musical=score.CueAt(cue.Start);
        bool solo=cue.Kind switch{
            StrobeKind.Impact=>musical.Energy<.55,
            StrobeKind.DropBurst=>musical.Energy<.75||ordinal%2!=0,
            StrobeKind.Phrase=>true,
            _=>false};
        if(!solo)return original;
        var pool=rig.Where(f=>original.ContainsKey(f.Id)&&!f.Moving).OrderBy(f=>f.Id).ToArray();
        if(pool.Length==0)pool=rig.Where(f=>original.ContainsKey(f.Id)).OrderBy(f=>f.Id).ToArray();
        if(pool.Length==0)return new();
        // Rotate independently of the selection currently highlighted in the UI.
        int id=pool[(ordinal/2)%pool.Length].Id;
        return new(){{id,original[id]}};
    }
    // When a prepared scene is fully dark, requesting the shutter alone
    // cannot emit visible light. This WHITE fallback applies ONLY to an
    // explicitly requested manual strobe and does not mutate show fixtures.
    public static Dictionary<int,StrobeValue> VisibleManualCommands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master){
        var rig=fixtures.ToArray();
        var result=Commands(rig,options,master,null,true);
        foreach(var f in rig){
            if(!result.TryGetValue(f.Id,out var command)||command.White)continue;
            if(f.Color.Equals("#000000",StringComparison.OrdinalIgnoreCase)&&(!f.Moving||f.White==0))
                result[f.Id]=command with{White=true};
        }
        return result;
    }
    public static Dictionary<int,StrobeValue> Commands(IEnumerable<Fixture> fixtures,StrobeOptions options,int master,StrobeCue? cue,bool manual=false){
        var result=new Dictionary<int,StrobeValue>();
        if(!options.Enabled||options.Level<=0||options.Speed<=0||master<=0||(!manual&&cue==null))return result;
        int level=Math.Min(Math.Clamp(master,0,100),Math.Clamp(options.Level,0,100));
        foreach(var f in fixtures){
            if(f.Moving&&!options.HeadsConfirmed||(!manual&&(f.Role==FixtureRole.Disabled||f.MusicGain<=0)))continue;
            bool target=options.Target switch{
                StrobeTarget.Par=>!f.Moving,StrobeTarget.Heads=>f.Moving,
                StrobeTarget.AllLed=>true,StrobeTarget.Selection or StrobeTarget.Group=>options.Ids?.Contains(f.Id)==true,
                StrobeTarget.Spatial=>manual?options.Ids?.Contains(f.Id)==true:(cue!.Value.Kind==StrobeKind.Impact&&options.HeadsConfirmed?f.Moving:!f.Moving&&RigGroups.Phase(f,true)==(cue.Value.Kind==StrobeKind.Suspense?0:cue.Value.Kind==StrobeKind.Impact?1:cue.Value.Phrase%2)),
                _=>false};
            if(!target)continue;
            int dim=manual?level:(int)Math.Round(level*Math.Clamp(f.MusicGain,0,100)/100.0);
            if(dim>0)result[f.Id]=new(dim,Math.Clamp(options.Speed,1,255),options.Color==StrobeColor.White);
        }
        if(cue?.Kind==StrobeKind.DropSequence&&result.Count>1){int first=result.Keys.Min();return new Dictionary<int,StrobeValue>{{first,result[first]}};}
        return result;
    }
}
