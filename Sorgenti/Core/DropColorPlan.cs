namespace PulseLight.Core;

public enum DropColorLayout { Banks, Center, Outer, LeftRight, HeadCounter, Unified }
// Color-only role assignment for the current musical phrase. No shutter, laser,
// motion, dimmer, ring, or intensity changes. Existing pure/custom themes remain exact.
public static class DropColorPlan
{
    static readonly DropColorLayout[] Bass=[DropColorLayout.Banks,DropColorLayout.Center,DropColorLayout.HeadCounter,DropColorLayout.Outer];
    static readonly DropColorLayout[] Club=[DropColorLayout.LeftRight,DropColorLayout.Outer,DropColorLayout.Banks,DropColorLayout.Unified,DropColorLayout.Center];
    static readonly DropColorLayout[] Other=[DropColorLayout.Center,DropColorLayout.HeadCounter,DropColorLayout.LeftRight,DropColorLayout.Unified];
    public static DropColorLayout Select(DriveKind kind,int phraseInDrop,int dropNumber){
        var bank=kind==DriveKind.BassDriven?Bass:kind==DriveKind.Electronic?Club:Other;
        return bank[(Math.Max(0,phraseInDrop)+Math.Max(0,dropNumber))%bank.Length];
    }
    public static int Lane(DropColorLayout layout,int index,int count,bool moving,int group){
        double x=count<=1?.5:index/(double)(count-1);
        return layout switch{
            DropColorLayout.Center=>moving?group:(Math.Abs(x-.5)<=.26?1:0),
            DropColorLayout.Outer=>moving?1-group:(Math.Abs(x-.5)>=.26?1:0),
            DropColorLayout.LeftRight=>moving?group:(x>=.5?1:0),
            DropColorLayout.HeadCounter=>moving?1:0,
            DropColorLayout.Unified=>0,
            _=>group==0?0:1};
    }
    public static void Render(ConcertCue cue,ThemeCue theme,DriveProfile profile,Fixture[] pars,Fixture[] heads,MusicSettings cfg,int phraseInDrop,int dropNumber){
        if(cue.Section!=MusicSection.Drop||!cfg.DropColorLayouts||cfg.Theme!=ColorTheme.Adaptive||!StageComposition.Active(cfg)||!cfg.IndependentHeadPalette||cfg.CustomPalette||!ColorThemes.Paired(theme.Theme)||!string.IsNullOrEmpty(cfg.SceneFor(cue.Section)))return;
        var layout=Select(MusicDrive.Effective(profile.Kind,cfg.Style,cue.Section),phraseInDrop,dropNumber);
        // Static per phrase, colors crossfade through the pre-existing RGBW smoothing.
        foreach(var lane in new[]{pars,heads})for(int i=0;i<lane.Length;i++){
            var f=lane[i];if(f.Role!=FixtureRole.Independent||f.Zone!=ZonePattern.Auto||f.MusicGain<=0||f.Intensity<=0)continue;
            // StageHarmony already explicitly shares the theme across PAR and heads.
            // Fixed themes and the previous non-unified mode remain untouched.
            ColorThemes.Apply(f,theme.Theme,Lane(layout,i,lane.Length,f.Moving,RigGroups.Phase(f))+(theme.WhiteFirst?1:0),cfg.NativeWhite);
        }
    }
}
