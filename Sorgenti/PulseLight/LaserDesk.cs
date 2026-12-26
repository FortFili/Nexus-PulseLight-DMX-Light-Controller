using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly LaserPreviewSettings laserPreview=new();
    readonly ComboBox laserModeBox=new(){ItemsSource=Enum.GetValues<LaserPreviewMode>(),SelectedItem=LaserPreviewMode.Off};
    Slider? visualLevel; TextBox? visualColor; TextBlock? visualLabel;
    readonly DmxLaserOutput laserOut=new(); CheckBox? laserArm; TextBlock? laserState; bool laserSync;
    string laserLive="";
    byte[] WithLaser(byte[] frame){LaserChannel.Apply(frame,show.Fixtures,laserOut,LaserVisual);if(laserOut.IsEnabled&&frame.Length==513){var live=string.Join(" / ",show.Fixtures.Where(f=>f.Moving).Select(f=>f.Address+LaserChannel.Offset<=512?frame[f.Address+LaserChannel.Offset].ToString():"-"));if(live!=laserLive){laserLive=live;UpdateLaserState();}}return frame;}
    void UpdateLaserState(){UpdateSessionReadout();if(laserState==null)return;laserState.Text=laserOut.IsEnabled?"LASER ARMATO · CH10 UKING"+(output!=null?" · DMX live":" · in attesa di DMX")+(laserLive==""?"":" · valori "+laserLive):"LASER DISARMATO · CH10 = 0";laserState.Foreground=Ui.B(laserOut.IsEnabled?"#FF8A8A":"#F8BB6B");}
    void DisarmLaser(){laserOut.Disarm();laserLive="";laserSync=true;if(laserArm!=null)laserArm.IsChecked=false;laserSync=false;UpdateLaserState();}
    readonly Dictionary<int,CheckBox> visualHeads=new();
    void RestoreVisualPreview(LaserPreviewSettings? saved){var cfg=saved!=null&&saved.IsValid()?saved:new LaserPreviewSettings();laserPreview.Level=cfg.Level;laserPreview.Color=cfg.Color;laserPreview.Heads=cfg.Heads.ToArray();if(visualLevel!=null)visualLevel.Value=cfg.Level;if(visualColor!=null)visualColor.Text=cfg.Color;foreach(var item in visualHeads)item.Value.IsChecked=cfg.Heads.Contains(item.Key);SetLaserPreview(cfg.Mode);}
    void SetLaserPreview(LaserPreviewMode m){laserModeBox.SelectedItem=m;laserPreview.Mode=m;PaintStage();Push();}
    double LaserVisual(Fixture head){if(digitalStandaloneMode||ambientActive||bridgeActive||bridgeResume>=0||head.Role==FixtureRole.Disabled||digitalFallbackActive)return 0;var p=CurrentPlan();double t=MusicPosition();bool ready=FullScoreRunning()&&!bridgeActive&&bridgeResume<0&&scorePlaying&&ClockFresh()&&p!=null&&t>=0&&t<p.Duration;
        if(laserPreview.Mode==LaserPreviewMode.Effects){if(blackout||!head.Moving||!laserPreview.Heads.Contains(head.Id)||!fxLayers.Any(l=>l.Ids.Contains(head.Id)))return 0;return Math.Clamp(head.Intensity/100.0*laserPreview.Level/100.0,0,1);}
        return LaserPreview.Level(laserPreview,head,blackout,ready,ready?p!.Score.CueAt(t):null,t,ready?p!.Score.SampleAt(t):null,ready?performances[p!.TrackId]:null,show.Music.Intensity);}
    UIElement BuildLaserPage(){
        var mode=laserModeBox;mode.SelectedItem=laserPreview.Mode=show.Music.LaserStartMode;mode.SelectionChanged+=(_,_)=>{if(mode.SelectedItem is LaserPreviewMode m)laserPreview.Mode=m;PaintStage();Push();};
        var level=new Slider{Minimum=0,Maximum=100,Value=laserPreview.Level,TickFrequency=1,IsSnapToTickEnabled=true};var label=Ui.T("Luminosità laser: 70%",12);level.ValueChanged+=(_,_)=>{laserPreview.Level=(int)level.Value;label.Text=$"Luminosità laser: {laserPreview.Level}%";PaintStage();Push();};
        visualLevel=level;visualLabel=label;var color=Ui.Box(laserPreview.Color);visualColor=color;var root=Ui.Stack(Ui.T("LASER / VISUAL DESIGN",19,"#F1EEFF",true),laserState=Ui.T("",12,"#F8BB6B",true),Ui.T("Laser delle UKING su CH10 (0-255), in anteprima e fisico. Manual usa la luminosità impostata. Music è un canale della scena compilata da Pulse Music: segue look, fasi e gruppi delle teste con le stesse dissolvenze della luce (impostazioni musicali incluse), e si spegne se lo show si ferma, va in blackout o il clock si perde. Effects segue intensità e destinazioni degli FX attivi. Il CH10 esce solo con laser armato, DMX live e blackout non attivo.",12,"#AABBD4"),mode,label,level,color,Ui.Btn("Applica colore virtuale",()=>{if(!EffectFavorite.ValidColor(color.Text.Trim())){MessageBox.Show("Usa #RRGGBB");return;}laserPreview.Color=color.Text.Trim();PaintStage();}));
        root.Children.Add(Ui.T("All’avvio viene caricata la modalità salvata nelle preferenze regia. La selezione live e le scene non cambiano questa preferenza. L’armo fisico riparte sempre spento.",12,"#AABBD4"));
        var arm=Toggle("Armo laser fisico (CH10 UKING)",false);laserArm=arm;
        arm.Checked+=(_,_)=>{if(laserSync)return;
            if(MessageBox.Show("DISCLAIMER\n\nVerifica classificazione, profilo DMX e percorso del fascio sulla testa reale. Evita il pubblico e le superfici riflettenti. Il software non rileva gli ostacoli.\n\nArmando, il CH10 (0-255) segue le modalità Manual, Music ed Effects. Blackout, stop dello show e disarmo lo riportano a 0. L'armo vale per questa sessione.","Laser fisico",MessageBoxButton.OKCancel,MessageBoxImage.Warning)!=MessageBoxResult.OK){DisarmLaser();return;}
            laserOut.Arm();UpdateLaserState();PaintStage();Push();};
        arm.Unchecked+=(_,_)=>{if(laserSync)return;laserOut.Disarm();laserLive="";UpdateLaserState();PaintStage();Push();};
        UpdateLaserState();
        foreach(var f in show.Fixtures.Where(x=>x.Moving)){var check=Toggle(f.Name,true);int id=f.Id;visualHeads[id]=check;check.Checked+=(_,_)=>{laserPreview.Heads=laserPreview.Heads.Append(id).Distinct().ToArray();PaintStage();Push();};check.Unchecked+=(_,_)=>{laserPreview.Heads=laserPreview.Heads.Where(x=>x!=id).ToArray();PaintStage();Push();};root.Children.Add(check);}
        root.Children.Add(Ui.Btn("Spegni laser (anteprima e CH10)",()=>{SetLaserPreview(LaserPreviewMode.Off);},"#38516C"));return Scroll(Ui.Card(root,"#192336"));
    }
}
