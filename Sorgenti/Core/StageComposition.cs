namespace PulseLight.Core;

// One shared musical look, with physical group roles. These are continuous dimmer
// envelopes, not additional shutter commands. Movement/ring/laser channels are untouched.
public enum StageLook { Existing, BuildTransfer, DropEntrance, GroupExchange, Ensemble, HeadsAnswer }
public sealed record StageCue(int Phrase,double Start,double End,StageLook Look,ColorTheme Theme,int LeadGroup);
public static class StageComposition {
    public static bool Active(MusicSettings cfg)=>cfg.StageHarmony&&cfg.SpatialDirector&&cfg.CinematicLayers;
    public static IReadOnlyList<StageCue> Compose(ConcertScore score,MusicSettings cfg,IReadOnlyList<DriveProfile> profiles,IReadOnlyList<ThemeCue> themes){
        var result=new List<StageCue>();int dropPhrase=0, exchange=0;
        foreach(var cue in score.Cues){
            var look=StageLook.Existing;int lead=exchange;
            if(Active(cfg)&&cfg.EffectBalance!=EffectBalance.Spatial&&string.IsNullOrEmpty(cfg.SceneFor(cue.Section))){
                var drive=MusicDrive.Effective(profiles[cue.Phrase].Kind,cfg.Style,cue.Section);
                bool energetic=MusicDrive.Driving(drive)&&cfg.Style!=MusicStyle.Chill&&cfg.Style!=MusicStyle.Cinematic;
                if(cue.Section==MusicSection.Build&&cue.End-cue.Start>=3&&energetic)look=StageLook.BuildTransfer;
                if(cue.Section==MusicSection.Drop){
                    if(cue.Phrase==0||score.Cues[cue.Phrase-1].Section!=MusicSection.Drop){dropPhrase=0;look=StageLook.DropEntrance;}
                    else if(energetic&&cue.End-cue.Start>=3){
                        look=(dropPhrase%4) switch{1=>StageLook.GroupExchange,2=>StageLook.Ensemble,3=>StageLook.HeadsAnswer,_=>StageLook.Existing};
                        if(cfg.EffectBalance==EffectBalance.Ensemble&&look==StageLook.GroupExchange)look=StageLook.Ensemble;
                    }
                    dropPhrase++;
                }
                if(look is StageLook.GroupExchange or StageLook.BuildTransfer or StageLook.HeadsAnswer){lead=exchange;exchange++;}
            }
            result.Add(new(cue.Phrase,cue.Start,cue.End,look,themes[cue.Phrase].Theme,lead));
        }
        return Array.AsReadOnly(result.ToArray());
    }
    static double Ease(double x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    public static double Transfer(double progress)=>Ease((progress-.25)/.50);
    public static double GroupLevel(int group,int lead,double progress,double floor){
        double mix=Transfer(progress);return floor+(1-floor)*(group==lead?1-mix:mix);
    }
    public static double BankLevel(int group,int lead,double progress,double floor,int[] banks){
        if(banks.Length<=1)return 1;
        if(banks.Length==2&&banks[0]==0&&banks[1]==1)return GroupLevel(group,((lead%2)+2)%2,progress,floor);
        int start=((lead%banks.Length)+banks.Length)%banks.Length;double p=Transfer(progress)*(banks.Length-1);
        int i=Math.Min(banks.Length-2,(int)Math.Floor(p));double mix=p-i;
        int a=banks[(start+i)%banks.Length],b=banks[(start+i+1)%banks.Length];
        return floor+(1-floor)*(group==a?1-mix:group==b?mix:0);
    }
    public static bool OwnsPar(Fixture f,MusicSettings cfg,MusicSection section)=>!f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&f.Zone==ZonePattern.Auto&&string.IsNullOrEmpty(cfg.SceneFor(section));
    public static void Render(StageCue stage,ConcertCue cue,ThemeCue theme,IList<Fixture> fixtures,double pos,MusicSettings cfg){
        if(!Active(cfg))return;
        // Group A/B/C is the physical assignment, not the alternating/parity bank.
        var pars=fixtures.Where(f=>OwnsPar(f,cfg,cue.Section)).ToArray();
        var heads=fixtures.Where(f=>f.Moving&&f.Role!=FixtureRole.Disabled&&f.MusicGain>0&&(cfg.IndependentHeadPalette||(f.Zone==ZonePattern.Auto&&string.IsNullOrEmpty(cfg.SceneFor(cue.Section))))).ToArray();
        double p=Math.Clamp((pos-stage.Start)/Math.Max(.001,stage.End-stage.Start),0,1);
        double edge=Ease(Math.Min(p,1-p)*5); // enter/leave the previous scene without a cut
        var parBanks=RigGroups.Banks(pars);var headBanks=RigGroups.Banks(heads);
        bool both=parBanks.Length>1;bool bothHeads=headBanks.Length>1;
        foreach(var f in pars.Concat(heads)){
            int bank=RigGroups.Bank(f);double cap=cfg.Intensity*Math.Clamp(f.MusicGain,0,100)/100.0;
            double current=f.Intensity,target=current;
            switch(stage.Look){
                case StageLook.BuildTransfer when !f.Moving&&both:
                    target=cap*(.45+.30*p)*BankLevel(bank,stage.LeadGroup,p,.25,parBanks);break;
                case StageLook.GroupExchange when !f.Moving&&both:
                    target=cap*(.70+.25*cue.Energy)*BankLevel(bank,stage.LeadGroup,p,.15,parBanks);break;
                case StageLook.Ensemble:
                    target=cap*(f.Moving?.50:.65)*(.78+.22*BankLevel(bank,stage.LeadGroup,p,.3,f.Moving?headBanks:parBanks));
                    target=Math.Max(current,target);break;
                case StageLook.HeadsAnswer when f.Moving&&bothHeads:
                    target=cap*(.50+.32*cue.Energy)*BankLevel(bank,stage.LeadGroup,p,.40,headBanks);break;
                case StageLook.HeadsAnswer when !f.Moving&&both:
                    target=cap*.60*BankLevel(bank,stage.LeadGroup+1,p,.30,parBanks);break;
            }
            if(stage.Look!=StageLook.Existing&&stage.Look!=StageLook.DropEntrance)
                f.Intensity=(int)Math.Round(Math.Clamp(current+(target-current)*edge,0,cap));
            // Explicit custom PAR palette and zones/scenes have priority. Independent
            // heads remain opt-in. The two device types now share the same color roles.
            if(theme.Theme!=ColorTheme.Legacy&&cfg.IndependentHeadPalette&&
                (f.Moving||!cfg.CustomPalette))
                ColorThemes.Apply(f,theme.Theme,bank+(theme.WhiteFirst?1:0),cfg.NativeWhite);
        }
    }
}
