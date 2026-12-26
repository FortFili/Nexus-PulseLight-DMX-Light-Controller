namespace PulseLight.Core;
public enum ShortcutKind { Preset, Favorite, Strobe, LaserPreview, LiveControl, Nexus, Scene, Composite }
public sealed class StrobeKeySettings {
    public int[] Ids{get;set;}=[];
    public int Level{get;set;}=50;
    public StrobeColor Color{get;set;}=StrobeColor.Scene;
    public double Seconds{get;set;}=1;
    public bool Hold{get;set;}=true;
    public bool IsValid(Show show)=>Ids is {Length:>0}&&Ids.Distinct().Count()==Ids.Length&&Ids.All(id=>show.Fixtures.Any(f=>f.Id==id))&&Level is >=0 and <=100&&Enum.IsDefined(Color)&&Seconds is .5 or 1 or 2 or 4;
}
public sealed class FxShortcut {
    public string Key{get;set;}="";
    public ShortcutKind Kind{get;set;}
    public string Target{get;set;}="";
    public EffectFavorite? PresetSettings{get;set;} // null: use current FX desk (legacy)
    public StrobeKeySettings? StrobeSettings{get;set;}
    public int[]? StopIds{get;set;} // optional fixed destination for StopScope
    // The only keyboard binding for a compound key; never duplicate physical keys.
    public List<FxShortcut> Actions{get;set;}=[];
    public bool Parallel{get;set;}=true;
    public bool SyncMusic{get;set;}=true;
}
public static class ShortcutMap {
    public static bool ValidKey(string? key)=>key!=null&&System.Text.RegularExpressions.Regex.IsMatch(key,"^[A-Z0-9]$");
    static bool IsAtomic(FxShortcut action)=>action.Kind is not (ShortcutKind.Composite);
    public static bool IsDmxFlash(string target)=>target is "DMX_FLASH" or "DMX_PULSE" or "DMX_PAR" or "DMX_HEADS";
    public static bool StartsShutter(FxShortcut action)=>action.Kind==ShortcutKind.Strobe&&action.Target=="Manual"||
        action.Kind==ShortcutKind.Nexus&&(IsDmxFlash(action.Target)||action.Target=="DUAL_FLASH");
    public static bool TargetExists(Show show,FxShortcut x)=>x.Kind switch{
        ShortcutKind.Scene=>show.Scenes.Any(s=>!string.IsNullOrEmpty(s.Id)&&s.Id==x.Target),
        ShortcutKind.Composite=>x.Actions is {Count:>=2 and <=8} && x.Actions.All(a=>a!=null&&IsAtomic(a)&&TargetExists(show,a))
            && x.Actions.Select(a=>(a.Kind,a.Target)).Distinct().Count()==x.Actions.Count
            && !x.Actions.Any(a=>a.Kind==ShortcutKind.Nexus&&(a.Target is "STOP" or "DUAL_FLASH" or "DMX_RELEASE" or "ALL_FIXED"))
            && !x.Actions.Any(a=>a.Kind==ShortcutKind.Strobe&&a.Target=="Stop"),
        ShortcutKind.Preset=>Enum.TryParse<Preset>(x.Target,out var p)&&Enum.IsDefined(p)&&p.ToString()==x.Target&&(x.PresetSettings==null||(x.PresetSettings.IsValid()&&x.PresetSettings.Preset==p&&x.PresetSettings.Scope==0&&x.PresetSettings.SelectedIds.Length>0&&x.PresetSettings.SelectedIds.Distinct().Count()==x.PresetSettings.SelectedIds.Length&&x.PresetSettings.SelectedIds.All(id=>show.Fixtures.Any(f=>f.Id==id)))),
        ShortcutKind.Favorite=>show.Favorites.Any(f=>f.Name==x.Target),
        ShortcutKind.Strobe=>x.Target=="Stop"&&x.StrobeSettings==null||x.Target=="Manual"&&(x.StrobeSettings==null||x.StrobeSettings.IsValid(show)),
        ShortcutKind.LaserPreview=>x.Target is "Manual" or "Music" or "Off",
        ShortcutKind.Nexus=>x.Target is "C1" or "C2" or "C3" or "C4" or "C5" or "C6" or "G1" or "G2" or "G3" or "M1" or "ALL" or "ALL_FIXED" or "FLASH" or "STOP" or "DMX_RELEASE" or "DUAL_FLASH"||IsDmxFlash(x.Target)
            ||x.Target.StartsWith("FX:",StringComparison.Ordinal)&&Enum.TryParse<NexusPattern>(x.Target[3..],out var pattern)&&Enum.IsDefined(pattern),
        ShortcutKind.LiveControl=>x.Target=="ReturnAuto"||x.Target=="StopScope"&&(x.StopIds==null||x.StopIds.Length>0&&x.StopIds.Distinct().Count()==x.StopIds.Length&&x.StopIds.All(id=>show.Fixtures.Any(f=>f.Id==id))),_=>false};
    public static void Assign(Show show,string key,Scene? scene,FxShortcut? effect){
        if(!ValidKey(key)||(scene==null)==(effect==null))throw new ArgumentException("Scegli un tasto e una destinazione");
        if(scene!=null&&!show.Scenes.Contains(scene)||effect!=null&&!TargetExists(show,effect))throw new ArgumentException("Destinazione non disponibile");
        // Explicit replacement of the key, not of unrelated mappings.
        Remove(show,key);
        if(scene!=null)scene.Key=key;
        else{effect!.Key=key;show.Shortcuts.Add(effect);}
    }
    // Adds to the SAME physical key. Existing scene-only and legacy shortcuts
    // are upgraded in memory and saved as a single composite entry.
    public static void Append(Show show,string key,Scene? scene,FxShortcut? effect){
        if(!ValidKey(key)||(scene==null)==(effect==null))throw new ArgumentException("Scegli un tasto e una destinazione");
        FxShortcut action=scene!=null
            ?new FxShortcut{Kind=ShortcutKind.Scene,Target=scene.Id}
            :effect!;
        if(!TargetExists(show,action)||action.Kind==ShortcutKind.Composite)throw new ArgumentException("Azione non disponibile");
        var oldScene=show.Scenes.FirstOrDefault(x=>x.Key==key);
        var old=show.Shortcuts.FirstOrDefault(x=>x.Key==key);
        var actions=new List<FxShortcut>();
        if(oldScene!=null)actions.Add(new FxShortcut{Kind=ShortcutKind.Scene,Target=oldScene.Id});
        if(old!=null){if(old.Kind==ShortcutKind.Composite)actions.AddRange(old.Actions);else actions.Add(old);}
        if(actions.Count==0){Assign(show,key,scene,effect);return;}
        if(actions.Any(a=>a.Kind==action.Kind&&a.Target==action.Target))throw new ArgumentException("Questa azione è già presente sul tasto");
        actions.Add(action);
        if(actions.Count>8)throw new ArgumentException("Massimo 8 azioni per tasto");
        var composite=new FxShortcut{Kind=ShortcutKind.Composite,Key=key,Actions=actions};
        if(!TargetExists(show,composite))throw new ArgumentException("Combinazione non compatibile: rimuovi STOP e usa un tasto separato");
        if(oldScene!=null)oldScene.Key="";
        if(old!=null)show.Shortcuts.Remove(old);
        show.Shortcuts.Add(composite);
    }
    public static void Remove(Show show,string key){foreach(var s in show.Scenes.Where(s=>s.Key==key))s.Key="";show.Shortcuts.RemoveAll(x=>x.Key==key);}
    public static void Validate(Show show){if(show.Favorites==null||show.Favorites.Any(f=>f==null||!f.IsValid())||show.Favorites.Select(f=>f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=show.Favorites.Count||show.Shortcuts==null||show.Shortcuts.Any(x=>x==null||!ValidKey(x.Key)||!TargetExists(show,x))||show.Scenes.Where(s=>s.Key!="").Select(s=>s.Key).Concat(show.Shortcuts.Select(x=>x.Key)).Distinct().Count()!=show.Scenes.Count(s=>s.Key!="")+show.Shortcuts.Count)throw new InvalidDataException("Scorciatoie non valide o duplicate");}
}
