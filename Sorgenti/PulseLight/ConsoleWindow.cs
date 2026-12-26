using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Text.Json;
using System.IO;
using PulseLight.Core;
using ShowModel = PulseLight.Core.Show;
using System.Globalization;
namespace PulseLight;
sealed partial class ConsoleWindow:Window {
 readonly string path=Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")=="1"
    ?System.IO.Path.Combine(System.IO.Path.GetTempPath(),"PulseLight-smoke-no-hardware-"+Guid.NewGuid().ToString("N"), "show.json")
    :System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseLight","show.json");
 ShowModel show=ShowModel.Default(); readonly HashSet<int> selected=[1]; bool edit, blackout, updating; int dragging=0; Point dragOffset;
 readonly Canvas stage=new(){ClipToBounds=true,Background=Ui.B("#0D1423")}; readonly System.Windows.Controls.Primitives.UniformGrid units=new(){Columns=7}; readonly StackPanel inspector=new(),scenePanel=new(); readonly TextBlock status=Ui.T("PREVIEW  /  OUTPUT OFF",13,"#F8BB6B",true), track=Ui.T("Pulse Music non collegato",16),clock=Ui.T("--:-- / --:--",12,"#A2AEC8"), next=Ui.T("Prossimo: —",12,"#A2AEC8"), selection=Ui.T("",16,"#F5F5FF",true); readonly ProgressBar meter=new(){Minimum=0,Maximum=100,Height=8,Foreground=Ui.B("#7CDBB8"),Background=Ui.B("#282F43")}; readonly TextBlock audioText=Ui.T("PCM —",12,"#A2AEC8"); readonly PasswordBox token=new(){Background=Ui.B("#111629"),Foreground=Ui.B("#E9EAF4"),Padding=new(6),MinWidth=180}; readonly TextBox pulseAddress=Ui.Box("127.0.0.1:18765"); readonly TextBox sceneName=Ui.Box(),sceneKey=Ui.Box(); CancellationTokenSource? link; PulseClient? client; readonly Button blackButton; readonly MusicDirector rhythm=new(); readonly DispatcherTimer liveTimer=new(){Interval=TimeSpan.FromMilliseconds(50)}, animationTimer=new(){Interval=TimeSpan.FromMilliseconds(33)}; readonly TextBlock rhythmText=Ui.T("AUTO SHOW  /  OFF",13,"#B7A7FF",true); readonly TextBox portBox=Ui.Box("COM12"); DmxOutput? output; bool auto; int strength=55; long lastAudio=-1; static long Stamp()=>System.Diagnostics.Stopwatch.GetTimestamp(); double AudioAge()=>lastAudio<0?double.PositiveInfinity:System.Diagnostics.Stopwatch.GetElapsedTime(lastAudio).TotalSeconds; string loadWarning=""; readonly List<FixtureArt> stageArt=new(), unitArt=new(); StageBeams? beams; bool allowMotion; readonly TextBlock txStatus=Ui.T("TX —",11,"#9AA6C0");
 public ConsoleWindow(){Title=ReleaseInfo.WindowTitle;Width=1520;Height=920;MinWidth=1160;MinHeight=740;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Ui.B("#0C1421");Foreground=Ui.B("#E9EAF4");FontFamily=new FontFamily("Segoe UI");try{Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/PulseLight.ico"));}catch{}
 try{if(File.Exists(path)){var data=JsonSerializer.Deserialize<ShowModel>(File.ReadAllText(path))??throw new InvalidDataException();data.Validate();foreach(var f in data.Fixtures)if(f.Address==0)f.Address=ShowModel.Default().Fixtures.First(x=>x.Id==f.Id).Address;DmxUniverse.Validate(data.Fixtures);show=data;foreach(var savedScene in show.Scenes)if(string.IsNullOrWhiteSpace(savedScene.Id))savedScene.Id=Guid.NewGuid().ToString("N");if(show.Music==null||!show.Music.IsValid())show.Music=new();strength=show.Music.Intensity;}}catch{loadWarning="Configurazione non leggibile: layout predefinito caricato; usa Salva per sostituirla.";}
 LoadDirectorPreferences();show.Music.UpgradeDirector();strength=show.Music.Intensity;
 var root=new Grid{Margin=new(12)};Content=root;root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});
 var top=new DockPanel{Margin=new(0,0,0,6)};var header=Ui.Stack(Ui.T("PULSE  /  NEXUS",27,"#F4F1FF",true),Ui.T("STUDIO  /  "+ReleaseInfo.Version,11,"#A99AFB",true));DockPanel.SetDock(header,Dock.Left);top.Children.Add(header);var topRight=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Rows=2,Width=554,HorizontalAlignment=HorizontalAlignment.Right};blackButton=Ui.Btn("■  BLACKOUT",()=>{if(blackout){blackout=false;}else{nexusLink?.Blackout();nexusExtraCucina=nexusExtraMobile=false;
                    if(nexusExtraACheck!=null)nexusExtraACheck.IsChecked=false;
                    if(nexusExtraBCheck!=null)nexusExtraBCheck.IsChecked=false;StopMusicSafely("BLACKOUT");return;}blackButton!.Content=blackout?"▶  RIPRISTINA":"■  BLACKOUT";RenderStage();Push();},"#922C4B");DockPanel.SetDock(topRight,Dock.Right);
 topRight.Children.Add(blackButton);
 topRight.Children.Add(Ui.Btn("Armo ESP",()=>OpenSystemSettings("NEXUS · Sicurezza"),"#28584F"));
 topRight.Children.Add(Ui.Btn("USB-DMX",Hardware));
 topRight.Children.Add(Ui.Btn("Monitor DMX",Monitor));
 topRight.Children.Add(Ui.Btn("▣  Salva show",Save,"#5340A6"));
 topRight.Children.Add(Ui.Btn("⚙  Impostazioni",()=>OpenSystemSettings("Panoramica"),"#275C56"));
 topRight.Children.Add(Ui.Btn("▣  Console 2",OpenOperatorMonitor,"#38516C"));topRight.Children.Add(Ui.Btn("Schermo ampio",()=>WindowState=WindowState==System.Windows.WindowState.Maximized?System.Windows.WindowState.Normal:System.Windows.WindowState.Maximized));top.Children.Add(topRight);
 var readouts=Ui.Stack(status,txStatus,nexusMiniStatus);readouts.Margin=new Thickness(12,0,8,0);readouts.VerticalAlignment=VerticalAlignment.Center;
 foreach(var line in new[]{status,txStatus,nexusMiniStatus}){
     line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
     line.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=line});
 }
 top.Children.Add(readouts);var headerStack=Ui.Stack(top);Ui.At(root,headerStack,0);
 var workspace=new Grid();workspace.ColumnDefinitions.Add(new(){Width=new(184)});workspace.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});Ui.At(root,workspace,1);
 var live=new Grid();live.RowDefinitions.Add(new(){Height=GridLength.Auto});live.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
 var devicesRibbon=new Expander{Header="DISPOSITIVI DMX  /  Panoramica e selezione",IsExpanded=false,
 Foreground=Ui.B("#D0C6FF"),Background=Ui.B("#172436"),Content=Ui.Card(units)};
 devicesRibbon.Margin=new(0,0,0,7);Ui.At(live,devicesRibbon,0);
 var center=new Grid();center.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star),MinWidth=270});center.ColumnDefinitions.Add(new(){Width=new(9)});center.ColumnDefinitions.Add(new(){Width=new(340),MinWidth=285});Ui.At(live,center,1);
 var stageGrid=new Grid();stageGrid.RowDefinitions.Add(new(){Height=GridLength.Auto});stageGrid.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});stageGrid.RowDefinitions.Add(new(){Height=GridLength.Auto});var tools=new StackPanel();var heading=Ui.T("PALCO FISICO   /   DMX + NEXUS",17,"#E9EAF4",true);heading.Margin=new(4,0,0,3);
 tools.Children.Add(heading);
 var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
 var editBtn=Ui.Btn("✥  Modifica palco",()=>{} ,"#295B56");
 editBtn.Click+=(_,_)=>{
     edit=!edit;editBtn.Content=edit?"✓  Fine modifica":"✥  Modifica palco";
     RenderStage();
 };
 actions.Children.Add(editBtn);
 actions.Children.Add(Ui.Btn("▣  Salva layout",()=>SaveNow(),"#38516C"));
 actions.Children.Add(Ui.Btn("⚙  Fixture / Patch",()=>OpenSystemSettings("DMX · Patch"),"#38516C"));
 actions.Children.Add(Ui.Btn("Seleziona tutte",()=>{
     selectedNexus=null;selected.Clear();foreach(var f in show.Fixtures)selected.Add(f.Id);Refresh();
 }));
 tools.Children.Add(actions);
 var advanced=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
 advanced.Children.Add(Ui.Btn("Reset NEXUS",ResetNexusLayout,"#38516C"));
 advanced.Children.Add(Ui.Btn("Reset DMX",()=>{
     if(MessageBox.Show(this,"Ripristinare le posizioni DMX? Rotazioni incluse.","Layout",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
     foreach(var f in show.Fixtures){var d=ShowModel.Default().Fixtures.First(x=>x.Id==f.Id);f.X=d.X;f.Y=d.Y;f.StageRotationDeg=0;}
     RenderStage();SaveNow();
 },"#38516C"));
 advanced.Children.Add(Ui.Btn("Gruppi",CustomRouting,"#38516C"));
 advanced.Children.Add(quickGroup);
 advanced.Children.Add(Ui.Btn("Seleziona gruppo",SelectQuickGroup));
 advanced.Children.Add(Ui.Btn("Gruppo A",()=>Group(f=>RigGroups.Bank(f)==0)));
 advanced.Children.Add(Ui.Btn("Gruppo B",()=>Group(f=>RigGroups.Bank(f)==1)));
 advanced.Children.Add(Ui.Btn("Gruppo C",()=>Group(f=>RigGroups.Bank(f)==2)));
 advanced.Children.Add(Ui.Btn("PAR",()=>Group(f=>!f.Moving)));
 advanced.Children.Add(Ui.Btn("HEAD",()=>Group(f=>f.Moving)));
 var more=new Expander{Header="Selezione avanzata / ripristino",IsExpanded=false,
     Foreground=Ui.B("#AFC4D8"),Content=new ScrollViewer{Content=advanced,
         HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=70}};
 tools.Children.Add(more);
Ui.At(stageGrid,tools,0);stage.Margin=new(0,12,0,8);Ui.At(stageGrid,stage,1);Ui.At(stageGrid,Ui.Stack(BuildScoreStrip(),Ui.T("Modifica palco → trascina un oggetto   •   Shift + rotella → ruota il simbolo   •   ESC → blackout   •   Output solo se armato",11,"#9AA6C0")),2);var stageCard=Ui.Card(stageGrid);stageCard.Margin=new(0,0,3,0);Ui.At(center,stageCard,0,0);
 var splitter=new GridSplitter{Width=7,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,Background=Ui.B("#43516A"),ShowsPreview=true,ToolTip="Trascina per ridimensionare palco e console"};Ui.At(center,splitter,0,1);Ui.At(center,Ui.Card(BuildControlDesk()),0,2);headerStack.Children.Add(BuildSessionBar());
 // Manual choreography authoring is no longer instantiated in the active workspace.
 liveWorkspace=live;workspaceBody.Content=live;Ui.At(workspace,workspaceBody,0,1);Ui.At(workspace,BuildNavigation(),0,0);
 var footer=new Grid{Margin=new(0,12,0,0)};footer.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});footer.ColumnDefinitions.Add(new(){Width=new(340)});var autoBar=new WrapPanel();var level=new Slider{Minimum=0,Maximum=100,Value=strength,Width=95,VerticalAlignment=VerticalAlignment.Center,ToolTip="Intensità Auto Show"};level.ValueChanged+=(_,_)=>{strength=(int)level.Value;show.Music.Intensity=strength;SyncMusicIntensity();};musicFooterLevel=level;autoBar.Children.Add(level);autoBar.Children.Add(rhythmText);var transportLine=new WrapPanel();transportLine.Children.Add(track);clock.Margin=new Thickness(12,0,0,0);transportLine.Children.Add(clock);var pulse=Ui.Stack(Ui.T("♫  PULSE MUSIC  /  API v1",11,"#A99AFB",true),transportLine,next,autoBar);var conn=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
 conn.Children.Add(Ui.Btn("Configura Pulse Music",()=>OpenSystemSettings("Pulse Music"),"#38516C"));
 conn.Children.Add(Ui.Btn("Collega",Connect,"#5340A6"));conn.Children.Add(Ui.Btn("Scollega",Disconnect));Ui.At(footer,pulse,0,0);Ui.At(footer,conn,0,1);Ui.At(root,Ui.Card(footer),2);
 stage.SizeChanged+=(_,_)=>RenderStage();stage.MouseMove+=StageMove;stage.MouseLeftButtonUp+=(_,_)=>EndDrag();stage.LostMouseCapture+=(_,_)=>{dragging=0;nexusDraggingId=null;};AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler(KeyPressed),true);AddHandler(Keyboard.PreviewKeyUpEvent,new KeyEventHandler(KeyReleased),true);Deactivated+=(_,_)=>{ReleaseHeldStrobe();ReleaseNexusKeys();};Closing+=(_,_)=>{StopDigitalCapture();ReleaseNexusKeys();nexusLink?.Blackout();nexusLink?.Dispose();nexusLink=null;preferencesTimer.Stop();if(Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")!="1")PersistDirectorPreferences();studioWorkspace?.Shutdown();animationTimer.Stop();liveTimer.Stop();Disconnect();Disarm();};Loaded+=(_,_)=>{RestoreNexusConnection();EnsureDigitalCapture();};liveTimer.Tick+=(_,_)=>Tick();liveTimer.Start();animationTimer.Tick+=(_,_)=>PaintStage();animationTimer.Start();Refresh();RestoreLivePreferences();StartDirectorMemory();if(loadWarning!="")MessageBox.Show(loadWarning,"PulseLight");
 }
}
