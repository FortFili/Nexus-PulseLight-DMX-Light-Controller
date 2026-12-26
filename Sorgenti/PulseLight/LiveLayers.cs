using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    static readonly IReadOnlyDictionary<int,(int Pan,int Tilt)> noPreviousHeads=new Dictionary<int,(int Pan,int Tilt)>();
    readonly Dictionary<int,(Fixture State,long Start)> liveSceneStates=new();
    readonly Dictionary<int,(Fixture State,long Start)> liveRelease=new();
    readonly Dictionary<int,Fixture> liveEntry=new();
    readonly CheckBox syncLiveFx=Toggle("Sincronizza FX con il beat di Pulse Music",true);
    int[] OwnedLiveIds()=>fxLayers.SelectMany(x=>x.Ids).Concat(liveSceneStates.Keys).Distinct().ToArray();
    void ReleaseLiveOwners(IEnumerable<int> ids){
        var requested=ids.ToHashSet();var owned=OwnedLiveIds().Where(requested.Contains).ToHashSet();
        var prior=!blackout?show.Fixtures.Where(f=>owned.Contains(f.Id)).Select(f=>f.Copy()).ToArray():Array.Empty<Fixture>();
        RemoveFxOwners(requested);
        foreach(var f in prior)liveRelease[f.Id]=(f,Stamp());
    }
    void ReturnLiveToAuto(){
        nexusFixed=false;
        ReleaseLiveOwners(OwnedLiveIds());UpdateDeckActive();
        if(!auto){if(!ambientActive)BeginAmbient();TickAmbient();Refresh();}
    }
    FxLayer? StartEffect(Preset preset,int[] ids,int bpm,int level,bool motion,string[] colors,bool parallel,bool sync){
        ids=ids.Where(id=>show.Fixtures.Any(f=>f.Id==id&&(preset!=Preset.ParRibbon||!f.Moving))).Distinct().ToArray();
        if(ids.Length==0){MessageBox.Show("Nessuna luce nella destinazione.");return null;}
        if(blackout){deckActive.Text="BLACKOUT · nessun FX live avviato";return null;}
        if(motion&&(!allowMotion||!show.Music.MotionPreferred)){deckActive.Text="Movimento non armato: FX solo colore/dimmer";motion=false;}
        // Physical motion is enabled only through the session bar.
        if(!auto&&!ambientActive&&fxLayers.Count==0)idleBase=show.Fixtures.Select(f=>f.Copy()).ToList();
        if(!parallel)ReleaseLiveOwners(OwnedLiveIds());
        RemoveFxOwners(ids);foreach(var f in show.Fixtures.Where(f=>ids.Contains(f.Id)))liveEntry[f.Id]=f.Copy();var plan=auto?CurrentPlan():null;
        double origin=plan==null?0:Math.Floor(plan.Score.BeatPosition(MusicPosition()));
        var layer=new FxLayer(preset,ids,bpm,level,motion,Stamp(),colors,sync,plan?.TrackId??"",origin);fxLayers.Add(layer);
        musicStoppedNotice=false;UpdateDeckActive();if(!auto){if(ambientActive)TickAmbient();else TickPreset();}return layer;
    }
    void RecallLiveLook(Scene scene){ApplyNexusScene(scene);
        var ids=scene.States.Select(f=>f.Id).ToHashSet();RemoveFxOwners(ids);
        foreach(var f in scene.States.Where(f=>show.Fixtures.Any(x=>x.Id==f.Id))){liveEntry[f.Id]=show.Fixtures.First(x=>x.Id==f.Id).Copy();liveSceneStates[f.Id]=(f.Copy(),Stamp());}
        UpdateDeckActive();
    }
    void ChangeLiveLook(Action<Fixture> apply){
        if(updating)return;
        if(!auto&&!ambientActive){Change(apply);return;}
        if(blackout)return;
        foreach(var f in show.Fixtures.Where(f=>selected.Contains(f.Id)&&f.Role!=FixtureRole.Disabled)){
            var state=liveSceneStates.TryGetValue(f.Id,out var prior)?prior.State.Copy():f.Copy();
            apply(state);RemoveFxOwners(new[]{f.Id});liveEntry[f.Id]=f.Copy();liveSceneStates[f.Id]=(state,Stamp());
        }
        UpdateDeckActive();
    }
    // Musical frame first, live color/dimmer and permitted movement second. No changes to the score.
    void ApplyLiveLayers(TrackPlan? plan,double pos,IReadOnlyDictionary<int,(int Pan,int Tilt)> previous){
        if(fxLayers.Count==0&&liveSceneStates.Count==0&&liveRelease.Count==0)return;
        var master=show.Music.Intensity;
        foreach(var layer in fxLayers){
            var fixtures=show.Fixtures.Where(f=>layer.Ids.Contains(f.Id)&&f.Role!=FixtureRole.Disabled).ToList();
            if(fixtures.Count==0)continue;
            var baseline=fixtures.ToDictionary(f=>f.Id,f=>f.Copy());
            bool move=plan!=null&&allowMotion&&show.Music.MotionPreferred&&layer.Motion&&Effects.Moves(layer.Preset);
            double elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(layer.Start).TotalSeconds;
            double beat=plan?.Score.BeatPosition(pos)??0;
            double seconds=layer.PhaseClock.Update(elapsed,layer.Sync?plan?.TrackId:null,beat,layer.Bpm,ShowPace.Factor(show.Music))*60.0/layer.Bpm;
            if(move)foreach(var f in fixtures.Where(f=>f.Moving))if(previous.TryGetValue(f.Id,out var prior)){f.Pan=prior.Pan;f.Tilt=prior.Tilt;}
            Effects.Apply(layer.Preset,fixtures,seconds,layer.Bpm,Math.Min(layer.Level,master),move,show.UseAlternateGroups,show.MirrorTilt,layer.Colors);
            foreach(var f in fixtures){
                LiveLook.Blend(f,liveEntry.TryGetValue(f.Id,out var entry)?entry:baseline[f.Id],Math.Clamp(elapsed/.5,0,1),master);if(elapsed>=.5)liveEntry.Remove(f.Id);
            }
        }
        foreach(var f in show.Fixtures)if(liveSceneStates.TryGetValue(f.Id,out var look)&&f.Role!=FixtureRole.Disabled){var baseline=liveEntry.TryGetValue(f.Id,out var entry)?entry:f.Copy();LiveLook.Scene(f,look.State,master);double fade=System.Diagnostics.Stopwatch.GetElapsedTime(look.Start).TotalSeconds/.5;LiveLook.Blend(f,baseline,fade,master);if(fade>=1)liveEntry.Remove(f.Id);}
        foreach(var id in liveRelease.Keys.ToArray()){
            var entry=liveRelease[id];double t=System.Diagnostics.Stopwatch.GetElapsedTime(entry.Start).TotalSeconds/.5;
            if(t>=1){liveRelease.Remove(id);continue;}
            var fixture=show.Fixtures.FirstOrDefault(f=>f.Id==id);if(fixture!=null)LiveLook.Blend(fixture,entry.State,t,master);
        }
    }
}
