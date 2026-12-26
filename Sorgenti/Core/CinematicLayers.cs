namespace PulseLight.Core;

// A phrase chooses a single lighting motif. Each fixture owns its own dimmer lane.
public static class CinematicLayers {
    static readonly string[][] HeadPalettes = [
        ["#E43A36","#FFBD68"], ["#AC4BD3","#FF82A8"], ["#F7D39B","#D33742"],
        ["#F77B30","#7945C6"], ["#F6E7D1","#FFFFFF"], ["#C42E75","#FFA543"],
        ["#B657CC","#FFE0B0"], ["#E24B30","#FFDF77"], ["#EF96BF","#9D336B"],
        ["#FFE1AE","#5436B9"], ["#DDBB82","#F35C4D"], ["#D7A6F5","#FAF0D8"] ];
    static readonly int[] BuildMotifs=[4,3,5,1,9], DropMotifs=[9,0,10,1,11,6,12,4], GrooveMotifs=[0,4,5,2,7,3,6,1,9,10,11,12];
    static readonly int[] LegacyDropSequence=[0,10,1,11,6,12,4,9], BassGroove=[13,4,19,0,20,7], ElectronicGroove=[17,2,13,5,14,18], DrivingBuild=[3,15,17,19], DrivingHeads=[0,3,1,7,4,5,2,6];
    static double U(double t)=>Math.Clamp(t,0,1);
    static double S(double t){t=U(t);return t*t*(3-2*t);}
    static int Mod(int x,int n)=>(x%n+n)%n;
    public static double Weight(int motif,int index,int count,double clock){
        if(count<=1)return .55+.45*S(.5+.5*Math.Cos(clock*Math.Tau/4));
        // Clock in musical beats. A scene holds before a smooth handover, not a flash train.
        double slotClock=clock/4; int slot=(int)Math.Floor(slotClock); double f=S((slotClock-slot-.65)/.35);
        double Step(int target)=>index==Mod(target,count)?1:0;
        double Relay(int a,int b)=>Step(a)*(1-f)+Step(b)*f;
        double distance=Math.Abs(index-(count-1)/2.0),maxDistance=(count-1)/2.0;
        double breath=.23+.47*S(.5+.5*Math.Cos(clock*Math.PI/4-index*.8));
        double Pair(int k)=>Mod(index/2-k,(count+1)/2)==0?1:0;
        double Alt(int k)=>Mod(index-k,2)==0?1:0;
        return motif switch {
            0=>Relay(slot,slot+1), // single chase, actual rests
            1=>Pair(slot)*(1-f)+Pair(slot+1)*f, // pair exchange
            2=>Alt(slot)*(1-f)+Alt(slot+1)*f, // alternating banks
            3=>S(1-Math.Abs(distance-(maxDistance*(.5+.5*Math.Cos(clock*Math.PI/8))))/1.1),
            4=>Step(slot)*.98+Step(slot+(count==2?1:2))*breath, // solo and responding breath
            5=>Math.Max(0,Math.Cos(clock*Math.PI/4-index*Math.Tau/count)), // travelling ribbon
            6=>Relay(-slot,-slot-1), // reverse chase
            7=>index==Mod(slot,count)?0:breath, // negative space
            8=>S(.5+.5*Math.Cos(clock*Math.PI/4-index*.9))*.75, // layered breath
            10=>.36+.64*S(.5+.5*Math.Cos(clock*Math.PI/4-index*Math.Tau/count)), // full-stage counterpoint
            11=>index==Mod(slot,count)?1:.18+.44*S(.5+.5*Math.Cos(clock*Math.PI/4-index*.8)), // solo over breathing wash
            12=>Math.Max(0,1-Math.Abs(distance-(maxDistance*(.5+.5*Math.Cos(clock*Math.PI/8))))/1.1), // fan with rests
            13=>.35+.65*S(.5+.5*Math.Cos(Math.Tau*(clock/4-index/(double)count))), // travelling crest above a full-stage wash
            14=>.20+.80*S(.5+.5*Math.Cos(Math.Tau*clock/4+(index/2)*Math.PI)), // complementary pairs
            15=>S(1-Math.Abs(distance-maxDistance*S(.5+.5*Math.Cos(Math.Tau*clock/8)))/1.4), // widening fan with negative space
            16=>.45+.55*S(.5+.5*Math.Cos(Math.Tau*clock/4+index*Math.PI/2)), // layered counterpoint
            17=>.42+.58*S(.5+.5*Math.Cos(Math.Tau*clock/8-index*Math.Tau/count)), // broad rotating wash
            18=>S(1-Math.Abs(index-(count-1)*S(.5+.5*Math.Cos(Math.Tau*clock/12)))/1.6), // travelling focus
            19=>.5+.5*S(.5+.5*Math.Cos(Math.Tau*clock/8+distance*.9)), // symmetric ensemble
            20=>.12+.88*Math.Max(0,Math.Cos(Math.Tau*clock/8-index*Math.Tau/count)), // layered ribbon with background
            _=>.75+.25*S(.5+.5*Math.Cos(clock*Math.PI/4-index*.35)) // ensemble, phased dimmers
        };
    }
    // Continuous crossfades along a numbered lane; hold each position before handover.
    public static double NumberedWeight(int index,int count,double phraseBeat,bool reverse){
        if(count<=1)return 1;
        double clock=Math.Max(0,phraseBeat)/4;int slot=(int)Math.Floor(clock);double blend=S((clock-slot-.65)/.35);
        int a=Mod(reverse?count-1-slot:slot,count),b=Mod(reverse?count-2-slot:slot+1,count);
        return (index==a?1-blend:0)+(index==b?blend:0);
    }
    public static bool EnsembleMotif(int motif)=>motif is 9 or 10 or 11 or 13 or 14 or 16 or 17 or 19 or 20;
    public static int MotifFor(MusicSection section,int phrase,int subscene,bool firstDrop){
        if(section==MusicSection.Drop&&firstDrop&&subscene==0)return 9;
        return section switch{MusicSection.Intro=>8,MusicSection.Break=>7,MusicSection.Build=>BuildMotifs[Mod(phrase+subscene,BuildMotifs.Length)],MusicSection.Drop=>DropMotifs[Mod(phrase+subscene,DropMotifs.Length)],_=>GrooveMotifs[Mod(phrase+subscene,GrooveMotifs.Length)]};
    }
    public static (int Motif,double Clock) DropArrangement(double sectionBeat){
        double b=Math.Max(0,sectionBeat);
        if(b<4)return (9,b); // entrance / full stage
        double cycle=b-4;int phase=(int)Math.Floor(cycle/12);double local=cycle-phase*12;
        return (LegacyDropSequence[Mod(phase,LegacyDropSequence.Length)],local);
    }
    public static double HeadWeight(MusicSection section,int phrase,int index,int count,double beat,bool ensemble){
        if(count<=1)return 1;
        double breath=.5+.5*S(.5+.5*Math.Cos(beat*Math.PI/4-index*Math.PI));
        if(ensemble)return breath;
        if(section==MusicSection.Break)return Weight(7,index,count,beat);
        return phrase%3==0?Weight(4,index,count,beat):breath;
    }
    public static string HeadColor(int phrase,int head,int bpm)=>HeadPalettes[Mod(phrase*5+bpm,HeadPalettes.Length)][Mod(head+phrase/3,2)];
    public static Fixture[] OrderPars(IEnumerable<Fixture> fixtures,ParSequenceOrder mode)=>mode==ParSequenceOrder.AdaptivePhysical?fixtures.OrderBy(f=>f.X).ThenBy(f=>f.Y).ThenBy(f=>f.Id).ToArray():fixtures.OrderBy(f=>f.Id).ToArray();
    public static double GroupWeight(int bank,int active,double blend)=>bank==active?1-blend:blend;
    public static bool Owns(Fixture f,MusicSettings cfg,MusicSection section)=>cfg.CinematicLayers&&cfg.SpatialDirector&&f.Role!=FixtureRole.Disabled&&f.Zone==ZonePattern.Auto&&string.IsNullOrEmpty(cfg.SceneFor(section));
    public static void Render(ConcertScore score,IList<Fixture> fixtures,double pos,MusicSettings cfg,EditorialCue? editorial,DriveProfile? profile=null){
        var cue=score.CueAt(pos);double beat=score.BeatPosition(pos),phraseBeat=Math.Max(0,beat-score.BeatPosition(cue.Start));
        var pars=OrderPars(fixtures.Where(f=>!f.Moving&&Owns(f,cfg,cue.Section)&&f.MusicGain>0),cfg.ParOrder);
        var heads=fixtures.Where(f=>f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&(cfg.IndependentHeadPalette||Owns(f,cfg,cue.Section))).OrderBy(f=>f.Id).ToArray();
        var sample=score.SampleAt(pos);double energy=Math.Clamp(cue.Energy,0,1);int phrase=cue.Phrase;
        double RoleWeight(Fixture f)=>f.Role switch{FixtureRole.Bass=>.55+.45*U(sample.Bass),FixtureRole.Melody=>.55+.45*U(sample.Mid),FixtureRole.Detail=>.55+.45*U(sample.High),FixtureRole.Wash=>.85,FixtureRole.Accent=>.6+.4*U(sample.Onset),_=>1};
        var drive=MusicDrive.Effective(profile?.Kind??DriveKind.Groove,cfg.Style,cue.Section);
        bool driving=MusicDrive.Driving(drive);
        int subscene=(int)Math.Floor(phraseBeat/8);
        bool firstDrop=cue.Section==MusicSection.Drop&&(phrase==0||score.Cues[phrase-1].Section!=MusicSection.Drop);
        int motif=MotifFor(cue.Section,phrase,subscene,firstDrop);
        double motifBeat=phraseBeat;
        if(cue.Section==MusicSection.Drop){
            int startPhrase=score.SectionSpan(phrase).First;
            double dropBeat=beat-score.BeatPosition(score.Cues[startPhrase].Start);
            var arrangement=profile==null?DropArrangement(dropBeat):MusicDrive.DropArrangement(dropBeat,drive);
            motif=arrangement.Motif;motifBeat=arrangement.Clock;
        }
        // 2.2.4: clock dei pattern piu veloce (i cambi di motivo restano sulla griglia musicale).
        motifBeat*=ShowPace.Factor(cfg,cue.Section);
        // Score micro-scenes may change the motif, but keep the sparse/ensemble distinction.
        if(editorial!=null&&cue.Section==MusicSection.Groove&&!EnsembleMotif(motif))motif=editorial.Motif switch{EditorialMotif.Staircase=>0,EditorialMotif.Answer=>4,EditorialMotif.CenterOut or EditorialMotif.OutsideIn=>3,EditorialMotif.Counterpoint=>2,EditorialMotif.NegativeSpace=>7,EditorialMotif.Ribbon or EditorialMotif.Diagonal=>5,_=>motif};
        // Keep the restrained editorial vocabulary for calm tracks, but use
        // differentiated continuous waves and counterpoint in rhythmic passages.
        if(profile!=null&&cue.Section==MusicSection.Groove&&driving){
            var rhythmicMotifs=drive==DriveKind.BassDriven?BassGroove:ElectronicGroove;
            motif=rhythmicMotifs[Mod(phrase+subscene,rhythmicMotifs.Length)];
        }
        if(profile!=null&&cue.Section==MusicSection.Build&&driving){
            motif=DrivingBuild[Mod(phrase+subscene,DrivingBuild.Length)];
        }
        // Keep the drop entrance intact. Select a different family only for subsequent looks.
        if(cue.Section is MusicSection.Groove or MusicSection.Drop or MusicSection.Build){
            if(motif!=9&&cfg.EffectBalance==EffectBalance.Ensemble&&!EnsembleMotif(motif))motif=17+2*Mod(phrase+subscene,2);
            else if(motif!=9&&cfg.EffectBalance==EffectBalance.Spatial&&EnsembleMotif(motif))motif=18;
        }
        double contrast=cfg.SpatialContrast/100.0;
        double baseLevel=cue.Section switch{MusicSection.Intro=>.28+.18*energy,MusicSection.Break=>.18+.16*energy,MusicSection.Build=>.48+.38*energy,MusicSection.Drop=>.75+.25*energy,_=>.45+.35*energy};
        if(driving&&cue.Section==MusicSection.Drop)baseLevel=Math.Max(baseLevel,.88+.12*energy);
        if(cfg.Style==MusicStyle.Chill)baseLevel*=.6;else if(cfg.Style==MusicStyle.Cinematic)baseLevel*=.8;else if(cfg.Style==MusicStyle.Festival)baseLevel=Math.Min(1,baseLevel*1.14);
        if(cue.Section==MusicSection.Break&&score.SampleAt(pos).Energy<.045)baseLevel*=.35;
        var physicalBanks=RigGroups.Banks(pars);
        for(int i=0;i<pars.Length;i++){
            var f=pars[i];double cap=cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0;double weight=Weight(motif,i,pars.Length,cue.Section==MusicSection.Drop&&(motif is 0 or 6)?motifBeat*2:motifBeat);
            if(!EnsembleMotif(motif)&&cfg.ParOrder==ParSequenceOrder.PhysicalGroups&&physicalBanks.Length>1){
                double clock=motifBeat/4;int slot=(int)Math.Floor(clock);double blend=S((clock-slot-.65)/.35);
                int bank=RigGroups.Bank(f);int active=Mod(slot,physicalBanks.Length);weight=bank==physicalBanks[active]?1-blend:bank==physicalBanks[(active+1)%physicalBanks.Length]?blend:0;
            }else if(!EnsembleMotif(motif)&&cfg.ParOrder==ParSequenceOrder.Numbered&&(motif is 0 or 6 or 7)&&(cue.Section is MusicSection.Groove or MusicSection.Drop)){
                // Alternates musical solo/answer, forward and reverse chase in fixture-ID order.
                weight=NumberedWeight(i,pars.Length,cue.Section==MusicSection.Drop?motifBeat*2:motifBeat,motif==6||(cue.Section!=MusicSection.Drop&&phrase%2!=0));
            }
            // High contrast is intentionally exact: no old wash leaking into silent lanes.
            double mix=contrast>=.8?1:contrast;
            f.Intensity=(int)Math.Round(Math.Min(cap,f.Intensity*(1-mix)+cap*baseLevel*weight*RoleWeight(f)*mix));
            if(!cfg.CustomPalette&&EnsembleMotif(motif)&&f.Intensity>0){
                // Separate color lanes even in a full-stage look.
                f.SetColor(HeadColor(phrase,i%2,(int)Math.Round(score.Bpm)));
            }
            if(!cfg.CustomPalette&&cue.Section==MusicSection.Drop&&f.Intensity>0&&(firstDrop||i==Mod(phrase,pars.Length))){
                // Sustained, smoothly fading white accent (not a strobe or repeated flash).
                double seconds=Math.Max(2,240/Math.Clamp(score.Bpm,60,200));
                double entry=firstDrop?S(1-(pos-cue.Start)/seconds):.35*S(1-(pos-cue.Start)/seconds);
                f.SetColor(ShowTransition.BlendColor(f.Color,"#FFFFFF",entry*.9));
            }
            if(f.Intensity==0){f.White=0;f.Ring=0;}
        }
        for(int i=0;i<heads.Length;i++){
            var f=heads[i];double cap=cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0;
            double weight=HeadWeight(cue.Section,phrase,i,heads.Length,motifBeat,EnsembleMotif(motif));
            if(driving&&cue.Section==MusicSection.Drop&&EnsembleMotif(motif))weight=.65+.35*S(.5+.5*Math.Cos(Math.Tau*motifBeat/4+i*Math.PI));
            f.Intensity=(int)Math.Round(Math.Min(cap,cap*baseLevel*weight*RoleWeight(f)));
            if(!cfg.IndependentHeadPalette&&!cfg.CustomPalette){
                // Own RGBW independently of a PAR palette, zone or assigned scene. Disable internal ring macros in automatic independent color mode.
                int paletteStep=phrase*7+subscene;
                f.SetColor(HeadColor(paletteStep,i,(int)Math.Round(score.Bpm)));
                // White light is an accent layer, not a permanent replacement for chromatic contrast.
                double entry=S(1-(pos-cue.Start)/Math.Max(.5,120/Math.Clamp(score.Bpm,60,200)));
                double w=cfg.NativeWhite?(cue.Section==MusicSection.Drop?entry*.85:cue.Section==MusicSection.Build?.25:phrase%5==4?.65:0):0;
                if(cfg.NativeWhite&&f.Color=="#FFFFFF")w=Math.Max(w,.85);
                if(w>0){f.Color=ShowTransition.BlendColor(f.Color,"#000000",w);f.White=(int)Math.Round(w*255);}
            }
            if(f.Intensity==0){f.White=0;f.Ring=0;}
        }
    }
    public static void RenderHeadPalette(ConcertScore score,IList<Fixture> fixtures,double pos,MusicSettings cfg,DriveProfile? profile=null){
        // Preserve the ring already selected by the score only with explicit opt-in
        // and without independent RGBW. Never invent or change a ring macro here.
        foreach(var fixture in fixtures.Where(f=>f.Moving))
            if(cfg.IndependentHeadPalette||!cfg.Rings||fixture.Role==FixtureRole.Disabled||fixture.MusicGain<=0||fixture.Intensity<=0)
                fixture.Ring=0;
        if(!cfg.IndependentHeadPalette&&cfg.CustomPalette)return;
        if(!cfg.IndependentHeadPalette&&!cfg.SpatialDirector)return;
        var cue=score.CueAt(pos);double beat=score.BeatPosition(pos);
        int subscene=(int)Math.Floor(Math.Max(0,beat-score.BeatPosition(cue.Start))/4);
        int phrase=cue.Phrase*7+subscene;
        var heads=fixtures.Where(f=>f.Moving).OrderBy(f=>f.Id).ToArray();
        for(int i=0;i<heads.Length;i++){
            var f=heads[i]; // Ring permission was resolved above; retain the score-selected value when permitted.
            if(f.Role==FixtureRole.Disabled||f.MusicGain<=0||f.Intensity<=0){f.Intensity=0;f.SetColor("#000000");continue;}
            // The final RGBW layer must win over previous zones and scenes in automatic mode.
            var kind=MusicDrive.Effective(profile?.Kind??DriveKind.Groove,cfg.Style,cue.Section);
            // High-energy bass passages have their own warm/white palette; no cool-only fallback.
            if(MusicDrive.Driving(kind)&&cue.Section==MusicSection.Drop){
                int choice=DrivingHeads[Mod(phrase,DrivingHeads.Length)];
                f.SetColor(HeadPalettes[choice][Mod(i+cue.Phrase/2,2)]);
            }else f.SetColor(HeadColor(phrase,i,(int)Math.Round(score.Bpm)));
            bool dropEntry=cue.Section==MusicSection.Drop&&(cue.Phrase==0||score.Cues[cue.Phrase-1].Section!=MusicSection.Drop);
            double entry=dropEntry?S(1-(pos-cue.Start)/Math.Max(2,240/Math.Clamp(score.Bpm,60,200))):0;
            double w=cfg.NativeWhite?(cue.Section==MusicSection.Drop?entry*.65:cue.Section==MusicSection.Build?.20:phrase%5==4?.55:0):0;
            if(cfg.NativeWhite&&f.Color=="#FFFFFF"){f.SetColor("#000000");f.White=255;}
            else if(w>0){f.Color=ShowTransition.BlendColor(f.Color,"#000000",w);f.White=(int)Math.Round(w*255);}
        }
    }

}
