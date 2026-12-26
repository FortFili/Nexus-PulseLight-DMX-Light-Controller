namespace PulseLight.Core;

// A normal LED bridge. Never emits macros or changes physical positioning.
public static class ContinuityLook {
    public static void Render(IList<Fixture> fixtures,IReadOnlyList<Fixture> previous,MusicSettings cfg,Scene? scene,double elapsed){
        ShowTransition.Hold(fixtures,previous,cfg,scene,elapsed,true);
        foreach(var f in fixtures){f.Ring=0;f.Mode="Manuale";}
        EnsureBed(fixtures,cfg);
    }
    public static void EnsureBed(IList<Fixture> fixtures,MusicSettings cfg){
        if(cfg.Intensity<=0||cfg.TransitionLevel<=0||fixtures.Any(f=>f.Role!=FixtureRole.Disabled&&f.Intensity>0&&(f.Color!="#000000"||f.White>0)))return;
        // If the previous/selected look is empty, fade up a restrained LED bed.
        var eligible=fixtures.Where(f=>!f.Moving&&LiveLook.Limit(f,cfg.Intensity)>0).OrderBy(f=>f.X).ThenBy(f=>f.Id).ToArray();
        if(eligible.Length==0)eligible=fixtures.Where(f=>LiveLook.Limit(f,cfg.Intensity)>0).ToArray();
        if(eligible.Length==0)return;
        var f0=eligible[0];f0.SetColor("#526B99");f0.Intensity=Math.Min(LiveLook.Limit(f0,cfg.Intensity),Math.Max(1,(int)Math.Round(LiveLook.Limit(f0,cfg.Intensity)*cfg.TransitionLevel/100.0*.35)));
    }
}
