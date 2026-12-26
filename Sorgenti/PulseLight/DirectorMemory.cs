using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    string PreferencesPath=>Path.Combine(Path.GetDirectoryName(path)!,"director-settings.json");
    readonly DispatcherTimer preferencesTimer=new(){Interval=TimeSpan.FromSeconds(1)};
    string lastPreferences="";
    void LoadDirectorPreferences(){try{if(File.Exists(PreferencesPath)){var saved=JsonSerializer.Deserialize<MusicSettings>(File.ReadAllText(PreferencesPath));if(saved?.IsValid()==true){show.Music=saved;selected.Clear();foreach(int id in saved.PreferredSelection.Where(id=>show.Fixtures.Any(f=>f.Id==id)))selected.Add(id);if(selected.Count==0)selected.Add(show.Fixtures[0].Id);}else throw new InvalidDataException("Preferenze regia non valide");}else if(show.Music.MotionPace==100&&show.Music.MotionVelocity==30){/* Migra solo la coppia di default 0.21, non i valori personalizzati. */show.Music.MotionPace=150;show.Music.MotionVelocity=65;}}catch(Exception e){try{if(File.Exists(PreferencesPath))File.Copy(PreferencesPath,PreferencesPath+".invalid-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));}catch{}loadWarning+=(loadWarning.Length>0?"\n":"")+e.Message;}}
    void CaptureLivePreferences(){var cfg=show.Music;cfg.PreferredSelection=selected.OrderBy(x=>x).ToArray();cfg.LivePreset=chosenPreset;cfg.LiveBpm=(int)deckTempo.Value;cfg.LiveLevel=(int)deckLevel.Value;cfg.LiveParallel=parallelFx.IsChecked==true;cfg.LiveCustom=deckCustom.IsChecked==true;cfg.LiveMotionPreferred=deckMotion.IsChecked==true;cfg.LiveScope=deckScope.SelectedIndex==6?7:deckScope.SelectedIndex>=7?6:Math.Max(0,deckScope.SelectedIndex);cfg.LiveGroup=deckScope.SelectedIndex>=7&&deckScope.SelectedIndex-7<show.Groups.Count?show.Groups[deckScope.SelectedIndex-7].Name:"";if(EffectFavorite.ValidColor(deckColorA.Text.Trim()))cfg.LiveColorA=deckColorA.Text.Trim();if(EffectFavorite.ValidColor(deckColorB.Text.Trim()))cfg.LiveColorB=deckColorB.Text.Trim();}
    void RestoreLivePreferences(){var cfg=show.Music;chosenPreset=cfg.LivePreset;deckTempo.Value=cfg.LiveBpm;deckLevel.Value=cfg.LiveLevel;parallelFx.IsChecked=cfg.LiveParallel;deckCustom.IsChecked=cfg.LiveCustom;deckMotion.IsChecked=cfg.LiveMotionPreferred;deckColorA.Text=cfg.LiveColorA;deckColorB.Text=cfg.LiveColorB;int g=show.Groups.FindIndex(x=>x.Name==cfg.LiveGroup);deckScope.SelectedIndex=cfg.LiveScope==7?6:cfg.LiveScope==6?(g>=0?g+7:0):cfg.LiveScope;UpdateDeckActive();}
    void PersistDirectorPreferences(bool notify=false){try{CaptureLivePreferences();
        if(!show.Music.IsValid())throw new InvalidDataException("Impostazioni non valide");
        string data=JsonSerializer.Serialize(show.Music,new JsonSerializerOptions{WriteIndented=true});
        if(data!=lastPreferences||!File.Exists(PreferencesPath)){Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);string tmp=PreferencesPath+".tmp";File.WriteAllText(tmp,data);File.Move(tmp,PreferencesPath,true);lastPreferences=data;}
        if(notify)status.Text="IMPOSTAZIONI REGIA SALVATE";
    }catch(Exception e){if(notify)MessageBox.Show(e.Message,"Memoria regia");else status.Text="MEMORIA REGIA: "+e.Message;}}
    void StartDirectorMemory(){if(Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")=="1")return;preferencesTimer.Tick+=(_,_)=>PersistDirectorPreferences();preferencesTimer.Start();}
    bool accentArmed,pulseArmed,strobeArmed;
    bool ArmMusicPreferences(){var cfg=show.Music;if(blackout){ShortcutNotice("Ripristina il blackout prima di armare la sessione");return false;}
        if(output!=null&&(cfg.MotionPreferred||cfg.StrobePreferred||cfg.AccentPreferred||cfg.PulsePreferred)&&MessageBox.Show(this,"Applica le preferenze salvate alla sessione fisica? Verifica spazio libero e profili, verifica la frequenza effettiva complessiva dei lampeggiamenti (CH5 non indica Hz); non usare lampeggiamenti con persone fotosensibili. In caso di dubbio lascia lo strobo disabilitato.","Armo regia",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return false;
        if(blackout)return false;StopManualStrobe();allowMotion=cfg.MotionPreferred;strobeArmed=cfg.StrobePreferred;accentArmed=cfg.AccentPreferred;pulseArmed=cfg.PulsePreferred;UpdateSessionReadout();return true;
    }
}
