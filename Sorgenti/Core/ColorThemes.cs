namespace PulseLight.Core;

// Colour decisions are made once per cue block, not once per keyframe.
public enum ColorTheme { Adaptive, Legacy, Red, Green, Blue, White, RedWhite, GreenWhite, BlueWhite, Amber, Violet, AmberWhite, VioletWhite }
public sealed record ThemeCue(int Phrase,double Start,double End,ColorTheme Theme,bool WhiteFirst=false);
public static class ColorThemes {
    static readonly ColorTheme[] Colors=[ColorTheme.Red,ColorTheme.Amber,ColorTheme.Blue,ColorTheme.Violet,ColorTheme.Green,ColorTheme.White];
    static readonly ColorTheme[] Drops=[ColorTheme.RedWhite,ColorTheme.Red,ColorTheme.BlueWhite,ColorTheme.Blue,ColorTheme.AmberWhite,ColorTheme.Amber,ColorTheme.GreenWhite,ColorTheme.Green,ColorTheme.VioletWhite,ColorTheme.Violet,ColorTheme.White];
    public static IReadOnlyList<ThemeCue> Compose(ConcertScore score,MusicSettings cfg,IReadOnlyList<DriveProfile>? profiles=null){
        if(StageComposition.Active(cfg)&&cfg.Theme==ColorTheme.Adaptive&&profiles!=null&&profiles.Count==score.Cues.Count)return ComposeStage(score,cfg,profiles);
        var result=new List<ThemeCue>();int block=0,dropBlock=0,held=0,pairedBlocks=0;bool whiteFirst=false;ColorTheme chosen=ColorTheme.Red;MusicSection? last=null;
        foreach(var cue in score.Cues){
            if(cfg.Theme!=ColorTheme.Adaptive)chosen=cfg.Theme;
            else if(last!=cue.Section||held>=Math.Clamp(cfg.ThemePhrases,1,4)){
                var next=cue.Section==MusicSection.Drop?Drops[dropBlock++%Drops.Length]:Colors[block++%Colors.Length];
                // Avoid repeating a look across neighbouring blocks even after a section change.
                if(next==chosen&&result.Count>0)next=cue.Section==MusicSection.Drop?Drops[dropBlock++%Drops.Length]:Colors[block++%Colors.Length];
                chosen=next;held=0;whiteFirst=Paired(chosen)&&pairedBlocks++%2==0;
            }
            result.Add(new(cue.Phrase,cue.Start,cue.End,chosen,cfg.Theme==ColorTheme.Adaptive&&whiteFirst));held++;last=cue.Section;
        }
        return Array.AsReadOnly(result.ToArray());
    }
    static ColorTheme Pure(ColorTheme theme)=>theme switch{
        ColorTheme.RedWhite=>ColorTheme.Red,ColorTheme.GreenWhite=>ColorTheme.Green,ColorTheme.BlueWhite=>ColorTheme.Blue,
        ColorTheme.AmberWhite=>ColorTheme.Amber,ColorTheme.VioletWhite=>ColorTheme.Violet,_=>theme};
    static ColorTheme WithWhite(ColorTheme theme)=>Pure(theme) switch{
        ColorTheme.Red=>ColorTheme.RedWhite,ColorTheme.Green=>ColorTheme.GreenWhite,ColorTheme.Blue=>ColorTheme.BlueWhite,
        ColorTheme.Amber=>ColorTheme.AmberWhite,ColorTheme.Violet=>ColorTheme.VioletWhite,_=>ColorTheme.White};
    static IReadOnlyList<ThemeCue> ComposeStage(ConcertScore score,MusicSettings cfg,IReadOnlyList<DriveProfile> profiles){
        var result=new List<ThemeCue>();ColorTheme family=ColorTheme.Red,chosen=family;int held=0,rotation=0,pairs=0;bool whiteFirst=false;MusicSection? last=null;
        foreach(var cue in score.Cues){
            if(last!=cue.Section||held>=Math.Clamp(cfg.ThemePhrases,1,4)){
                var drive=MusicDrive.Effective(profiles[cue.Phrase].Kind,cfg.Style,cue.Section);
                ColorTheme[] bank=drive switch{
                    DriveKind.BassDriven=>[ColorTheme.Red,ColorTheme.Amber,ColorTheme.Violet,ColorTheme.Green,ColorTheme.Blue],
                    DriveKind.Electronic=>[ColorTheme.Blue,ColorTheme.Violet,ColorTheme.Green,ColorTheme.Red,ColorTheme.Amber],
                    DriveKind.Groove=>[ColorTheme.Amber,ColorTheme.Red,ColorTheme.Green,ColorTheme.Blue,ColorTheme.Violet],
                    DriveKind.Melodic=>[ColorTheme.Violet,ColorTheme.Amber,ColorTheme.Blue,ColorTheme.Red,ColorTheme.Green],
                    _=>[ColorTheme.Blue,ColorTheme.Violet,ColorTheme.Amber,ColorTheme.White,ColorTheme.Green]};
                // Keep the build's hue at the impact. Introduce white as a new role,
                // then allow the pure hue to breathe before selecting another family.
                if(cue.Section==MusicSection.Drop&&last!=MusicSection.Drop){
                    if(last==null||family==ColorTheme.White)family=bank[rotation++%bank.Length];
                    chosen=WithWhite(family);
                }else if(cue.Section==MusicSection.Drop&&Paired(chosen))chosen=family;
                else if(cue.Section==MusicSection.Build&&last!=MusicSection.Build&&last!=null)chosen=family;
                else{
                    var next=bank[rotation++%bank.Length];if(next==family&&result.Count>0)next=bank[rotation++%bank.Length];
                    family=next;chosen=cue.Section==MusicSection.Drop?WithWhite(family):family;
                }
                whiteFirst=Paired(chosen)&&pairs++%2==0;held=0;
            }
            result.Add(new(cue.Phrase,cue.Start,cue.End,chosen,whiteFirst));held++;last=cue.Section;
        }
        return Array.AsReadOnly(result.ToArray());
    }
    public static bool Paired(ColorTheme theme)=>theme is ColorTheme.RedWhite or ColorTheme.GreenWhite or ColorTheme.BlueWhite or ColorTheme.AmberWhite or ColorTheme.VioletWhite;
    public static string Hue(ColorTheme theme)=>theme switch{
        ColorTheme.Red or ColorTheme.RedWhite=>"#FF0000",ColorTheme.Green or ColorTheme.GreenWhite=>"#00FF00",ColorTheme.Blue or ColorTheme.BlueWhite=>"#0000FF",ColorTheme.Amber or ColorTheme.AmberWhite=>"#FF9400",ColorTheme.Violet or ColorTheme.VioletWhite=>"#9C36FF",_=>"#FFFFFF"};
    // In a two-tone look odd lanes own white; the caller can swap lane roles per block.
    // True white uses only W on RGBW heads; RGB-only PARs use RGB white.
    public static void Apply(Fixture fixture,ColorTheme theme,int index,bool nativeWhite){
        if(theme is ColorTheme.Legacy or ColorTheme.Adaptive)return;
        if(fixture.Role==FixtureRole.Disabled||fixture.MusicGain<=0||fixture.Intensity<=0){fixture.SetColor("#000000");return;}
        var color=Paired(theme)&&index%2==1?"#FFFFFF":Hue(theme);
        if(color=="#FFFFFF"&&nativeWhite&&fixture.Moving){fixture.SetColor("#000000");fixture.White=255;}
        else fixture.SetColor(color);
    }
}
