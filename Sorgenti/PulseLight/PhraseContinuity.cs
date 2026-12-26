using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    string paletteTrack="";int palettePhrase=-1;long paletteStart=-1;double paletteFadeSeconds=.45;
    readonly Dictionary<int,string> paletteBase=new();
    Dictionary<int,string> previousPalette=new();
    void ResetPaletteContinuity(){paletteTrack="";palettePhrase=-1;paletteStart=-1;paletteBase.Clear();previousPalette.Clear();}
    void BlendPhrasePalette(TrackPlan plan,double pos){
        var cue=plan.Score.CueAt(pos);
        if(paletteTrack!=plan.TrackId||bridgeActive||bridgeResume>=0){ResetPaletteContinuity();paletteTrack=plan.TrackId;palettePhrase=cue.Phrase;}
        else if(palettePhrase!=cue.Phrase){
            palettePhrase=cue.Phrase;paletteBase.Clear();
            if(cue.Section!=MusicSection.Drop&&!show.Music.CustomPalette&&string.IsNullOrEmpty(show.Music.SceneFor(cue.Section))) {
                foreach(var item in previousPalette)paletteBase[item.Key]=item.Value;
                paletteFadeSeconds=show.Music.AdaptivePhraseFade?DirectorColorTiming.FadeSeconds(plan.Score,pos):.45;paletteStart=Stamp();
            }else paletteStart=-1;
        }
        if(paletteStart>=0){
            double t=System.Diagnostics.Stopwatch.GetElapsedTime(paletteStart).TotalSeconds/paletteFadeSeconds;
            if(t>=1){paletteStart=-1;paletteBase.Clear();}
            else {t=Math.Clamp(t,0,1);t=t*t*(3-2*t);foreach(var f in show.Fixtures)if(f.Intensity>0&&f.Role!=FixtureRole.Disabled&&paletteBase.TryGetValue(f.Id,out var color))f.Color=ShowTransition.BlendColor(color,f.Color,t);}
        }
        previousPalette=show.Fixtures.ToDictionary(f=>f.Id,f=>f.Color);
    }
}
