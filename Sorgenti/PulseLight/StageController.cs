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
sealed partial class ConsoleWindow {
 bool dmxStageWasDragged;
 readonly Dictionary<int,Border> dmxStageItems=new();
 void Select(int id){if(selectedNexus!=null)selectedNexus=null;if((Keyboard.Modifiers&ModifierKeys.Control)!=0){if(!selected.Add(id))selected.Remove(id);if(selected.Count==0)selected.Add(id);}else{selected.Clear();selected.Add(id);}Refresh();ShowLivePage("Controlli");}
 void Refresh(){RenderUnits();RenderStage();RenderInspector();RenderScenes();UpdateDeckSelection();Push();}
 void RenderUnits(){units.Children.Clear();unitArt.Clear();foreach(var f in show.Fixtures){int id=f.Id;var b=Ui.Btn("",()=>Select(id),selected.Contains(id)?"#5B48B5":"#293249");var art=new FixtureArt(f,()=>blackout,false);unitArt.Add(art);var name=Ui.T($"{f.Name} · {f.Address:000}",11,"#F2F4FF",true);name.HorizontalAlignment=HorizontalAlignment.Center;var group=Ui.T($"GRUPPO {RigGroups.Name(f)}",9,RigGroups.Bank(f)==0?"#9FC9FF":RigGroups.Bank(f)==1?"#D4A8FF":"#76D6B2");group.Text+=$" · {f.Role}";group.HorizontalAlignment=HorizontalAlignment.Center;var content=Ui.Stack(art,name,group);content.HorizontalAlignment=HorizontalAlignment.Center;b.Content=content;b.MinWidth=0;b.MinHeight=82;units.Children.Add(b);}}
 void PaintStage(){foreach(var art in stageArt)art.InvalidateVisual();foreach(var art in unitArt)art.InvalidateVisual();beams?.InvalidateVisual();PaintNexusStage();}
 void RenderStage(){
     // Never recreate the visual tree while a device is being dragged.
     if(dragging!=0||nexusDraggingId!=null)return;
     stage.Children.Clear();stageArt.Clear();dmxStageItems.Clear();beams=null;
     double w=stage.ActualWidth,h=stage.ActualHeight;if(w<100||h<100)return;
     double sx=Math.Max(1,w-112),sy=Math.Max(1,h-78);
     beams=new StageBeams(show.Fixtures,()=>blackout,LaserVisual,()=>laserPreview.Color){Width=w,Height=h};
     stage.Children.Add(beams);
     foreach(var f in show.Fixtures){
         double x=56+f.X*sx,y=39+f.Y*sy;
         var art=new FixtureArt(f,()=>blackout);stageArt.Add(art);
         var body=new Border{Width=110,Height=78,Background=Ui.B("#192335"),
             BorderBrush=Ui.B(selected.Contains(f.Id)?"#B5A5FF":"#46516B"),
             BorderThickness=new(selected.Contains(f.Id)?2:1),CornerRadius=new(9),
             Cursor=edit?Cursors.SizeAll:Cursors.Hand,Child=art,
             ToolTip=$"{f.Name} · DMX {f.Address:000} · rotazione grafica {f.StageRotationDeg}°",
             RenderTransformOrigin=new System.Windows.Point(.5,.5),RenderTransform=new RotateTransform(f.StageRotationDeg)};
         Canvas.SetLeft(body,x-55);Canvas.SetTop(body,y-39);
         int id=f.Id;
         body.MouseLeftButtonDown+=(_,e)=>{
             e.Handled=true;
             if(edit){
                 selectedNexus=null;selected.Clear();selected.Add(id);
                 dragging=id;dmxStageWasDragged=false;
                 var p=e.GetPosition(stage);dragOffset=new(p.X-x,p.Y-y);
                 stage.CaptureMouse();
             }else Select(id);
         };
         body.MouseWheel+=(_,e)=>{
             if(!edit||(Keyboard.Modifiers&ModifierKeys.Shift)==0)return;
             f.StageRotationDeg=(f.StageRotationDeg+(e.Delta>0?15:345))%360;
             body.RenderTransform=new RotateTransform(f.StageRotationDeg);
             e.Handled=true;SaveNow();
         };
         stage.Children.Add(body);dmxStageItems[id]=body;
     }
     AddNexusStage(w,h);
 }
 void StageMove(object sender,MouseEventArgs e){
     if(nexusDraggingId!=null){
         if(e.LeftButton==MouseButtonState.Pressed)MoveNexusStage(e.GetPosition(stage));
         else EndDrag();
         return;
     }
     if(dragging==0)return;
     if(e.LeftButton!=MouseButtonState.Pressed){EndDrag();return;}
     var f=show.Fixtures.First(x=>x.Id==dragging);var p=e.GetPosition(stage);
     double nx=Math.Clamp((p.X-dragOffset.X-56)/Math.Max(1,stage.ActualWidth-112),0,1);
     double ny=Math.Clamp((p.Y-dragOffset.Y-39)/Math.Max(1,stage.ActualHeight-78),0,1);
     if(Math.Abs(nx-f.X)+Math.Abs(ny-f.Y)<.00001)return;
     f.X=nx;f.Y=ny;dmxStageWasDragged=true;
     // Update the existing canvas item, not the entire stage; mouse capture survives.
     if(dmxStageItems.TryGetValue(f.Id,out var tile)){
         Canvas.SetLeft(tile,f.X*Math.Max(1,stage.ActualWidth-112)+1);
         Canvas.SetTop(tile,f.Y*Math.Max(1,stage.ActualHeight-78));
     }
     beams?.InvalidateVisual();
 }
 void EndDrag(){
 if(nexusDraggingId!=null){bool nexusChanged=nexusStageWasDragged;string id=nexusDraggingId;
     nexusDraggingId=null;nexusStageWasDragged=false;stage.ReleaseMouseCapture();RenderStage();
     if(nexusChanged)SaveNow();ShowNexusInspector(id);return;}
 if(dragging==0)return;
 bool changed=dmxStageWasDragged;dmxStageWasDragged=false;dragging=0;
 stage.ReleaseMouseCapture();RenderStage();if(changed)SaveNow();
 RenderInspector();UpdateDeckSelection();ShowLivePage("Controlli");}
 void Change(Action<Fixture> a){if(updating)return;idleBase.Clear();ExitAutoForManual();RemoveFxOwners(selected);UpdateDeckActive();auto=false;foreach(var f in show.Fixtures.Where(f=>selected.Contains(f.Id)))a(f);PaintStage();Push();}
 void RenderInspector(){updating=true;inspector.Children.Clear();var f=show.Fixtures.First(x=>selected.Contains(x.Id));var head=show.Fixtures.FirstOrDefault(x=>selected.Contains(x.Id)&&x.Moving)??f;selection.Text=selected.Count==1?f.Name+"  /  CONTROLLI":$"{selected.Count} UNITÀ SELEZIONATE";var palette=new WrapPanel();foreach(var c in new[]{"#FF0000","#00FF00","#0000FF","#FFFF00","#00FFFF","#FF00FF","#FF8000","#FFFFFF"}){var b=Ui.Btn("  ",()=>{ChangeLiveLook(x=>x.SetColor(c));RenderInspector();},c);b.Width=38;b.Height=31;palette.Children.Add(b);}inspector.Children.Add(Ui.T("Colore",12));inspector.Children.Add(palette);var hex=Ui.Box(f.Color);inspector.Children.Add(hex);inspector.Children.Add(Ui.Btn("Applica HEX",()=>{if(!System.Text.RegularExpressions.Regex.IsMatch(hex.Text,"^#[0-9a-fA-F]{6}$")){MessageBox.Show("Usa #RRGGBB");return;}ChangeLiveLook(x=>x.SetColor(hex.Text));RenderInspector();}));inspector.Children.Add(Ui.Btn("Test RGB isolato (rosso 15%)",PureTest,"#374B61"));AddSlider("Intensità",f.Intensity,v=>ChangeLiveLook(x=>x.Intensity=v));if(show.Fixtures.Any(x=>selected.Contains(x.Id)&&x.Moving)){AddAngleSlider("Pan",head.Pan,450,v=>Change(x=>{if(x.Moving)x.Pan=MirrorValue(x,head,v,false);}));AddAngleSlider("Tilt",head.Tilt,180,v=>Change(x=>{if(x.Moving)x.Tilt=MirrorValue(x,head,v,true);}));if(selected.Count==1){inspector.Children.Add(Ui.Btn("Calibra anteprima testa",()=>CalibratePreview(head),"#38516C"));inspector.Children.Add(Ui.Btn("Limiti pan / tilt",()=>EditMotionBounds(head),"#235B50"));inspector.Children.Add(Ui.T($"Pan {head.PanMin}–{head.PanMax}% · Tilt {head.TiltMin}–{head.TiltMax}%",11,"#7CDBB8"));}}
 if(show.Fixtures.Any(x=>selected.Contains(x.Id)&&x.Moving)){AddSlider("Bianco",head.White*100/255,v=>ChangeLiveLook(x=>{if(x.Moving)x.White=v*255/100;}));AddSlider("Velocità movimento (lento → veloce)",100-head.MoveSpeed*100/255,v=>Change(x=>{if(x.Moving)x.MoveSpeed=255-v*255/100;}));var effects=new[]{"00  Off","10  White Chase","20  Ocean Chase","30  RGB Chase","40  Rainbow Snake","50  RGB Wheel","60  Fire Forest","70  Aqua Wheel","80  Neon Wheel","90  Green Runner","100  Red Runner","110  Blue Runner","120  Green Fill","130  Red Fill","140  Blue Fill","150  Yellow Fill","160  Fill II","170  RG Cross","180  RB Cross","190  Rainbow Cross"};var ring=new ComboBox{ItemsSource=effects,SelectedItem=effects.FirstOrDefault(e=>int.Parse(e.Split(' ')[0])==head.Ring),Margin=new(0,4,0,9)};ring.SelectionChanged+=(_,_)=>{if(ring.SelectedItem is string e)Change(x=>{if(x.Moving)x.Ring=int.Parse(e.Split(' ')[0]);});};inspector.Children.Add(Ui.T("LED Ring (effetti interni)",12));inspector.Children.Add(ring);AddSlider("Velocità anello",head.RingSpeed*100/255,v=>Change(x=>{if(x.Moving)x.RingSpeed=v*255/100;}));}var mode=new ComboBox{ItemsSource=new[]{"Manuale","Auto PAR"},SelectedItem=f.Mode,Margin=new(0,4,0,9)};mode.SelectionChanged+=(_,_)=>{if(mode.SelectedItem is string s){if(s=="Auto PAR"&&output!=null){MessageBox.Show("Il programma automatico interno può lampeggiare. Usa Auto Show per una coreografia controllata.");return;}Change(x=>x.Mode=s);}};inspector.Children.Add(Ui.T("Modalità (configurazione)",12));inspector.Children.Add(mode);AddSlider("Velocità effetti PAR",f.EffectSpeed*100/255,v=>Change(x=>{if(!x.Moving)x.EffectSpeed=v*255/100;}));if(selected.Count==1){var calibration=new Expander{Header="Calibrazione colore (attenuazione)",Foreground=Ui.B("#DCE5F8"),Margin=new(0,5,0,8)};var cal=new StackPanel();foreach(var item in new (string Name,int Value,Action<int> Set)[]{("Rosso",f.RedGain,v=>f.RedGain=v),("Verde",f.GreenGain,v=>f.GreenGain=v),("Blu",f.BlueGain,v=>f.BlueGain=v),("Bianco",head.WhiteGain,v=>head.WhiteGain=v)}){if(!f.Moving&&item.Name=="Bianco")continue;var t=Ui.T($"{item.Name} {item.Value}%",12);var sl=new Slider{Minimum=0,Maximum=100,Value=item.Value,Margin=new(0,4,0,8)};sl.ValueChanged+=(_,_)=>{int v=(int)Math.Round(sl.Value);t.Text=$"{item.Name} {v}%";Change(_=>item.Set(v));};cal.Children.Add(t);cal.Children.Add(sl);}cal.Children.Add(Ui.Btn("Ripristina calibrazione",()=>{Change(x=>{x.RedGain=x.GreenGain=x.BlueGain=x.WhiteGain=100;});RenderInspector();}));calibration.Content=cal;inspector.Children.Add(calibration);var address=Ui.Box(f.Address.ToString());inspector.Children.Add(Ui.T("Indirizzo DMX — 1–512",12));inspector.Children.Add(address);inspector.Children.Add(Ui.Btn("Imposta e salva indirizzo",()=>{if(output!=null){MessageBox.Show("Disarma DMX prima di cambiare indirizzo");return;}if(int.TryParse(address.Text,out int a)&&a>=1&&a<=512){CommitAddresses(new Dictionary<int,int>{{f.Id,a}});}else MessageBox.Show("Indirizzo 1–512");}));}if(selected.Count==1)AddDmxRotationEditor(inspector,f);updating=false;}
 void AddSlider(string name,int value,Action<int> change){var text=Ui.T($"{name}  {value}%",12);var slider=new Slider{Minimum=0,Maximum=100,Value=value,Margin=new(0,5,0,12)};slider.ValueChanged+=(_,_)=>{var n=(int)Math.Round(slider.Value);text.Text=$"{name}  {n}%";change(n);};inspector.Children.Add(text);inspector.Children.Add(slider);}
 readonly CheckBox sceneOnlyScope=Toggle("Salva soltanto la destinazione FX (look solo live)",false);
 bool SceneInUse(Scene s)=>new[]{show.Music.IntroScene,show.Music.GrooveScene,show.Music.BuildScene,show.Music.DropScene,show.Music.BreakScene,show.Music.TransitionScene}.Contains(s.Id)
     || show.Shortcuts.Any(k=>k.Kind==ShortcutKind.Composite&&k.Actions.Any(a=>a.Kind==ShortcutKind.Scene&&a.Target==s.Id));
 void Capture(){try{var ids=sceneOnlyScope.IsChecked==true?ScopeIds():show.Fixtures.Select(f=>f.Id).ToArray();if(ids.Length==0){MessageBox.Show("Nessuna luce da salvare.");return;}show.Capture(sceneName.Text,sceneKey.Text.Trim().ToUpperInvariant());show.Scenes[^1].States.RemoveAll(f=>!ids.Contains(f.Id));show.Scenes[^1].VisualPreview=laserPreview.Copy();CaptureNexusScene(show.Scenes[^1]);if(!SaveNow()){show.Scenes.RemoveAt(show.Scenes.Count-1);return;}sceneName.Clear();sceneKey.Clear();RenderScenes();}catch(Exception e){MessageBox.Show(e.Message);}}
 void UpdateSavedLook(Scene s){if(MessageBox.Show(this,"Sostituire colore, intensità e stato delle stesse luci? Nome, tasto e associazioni restano.","Aggiorna look",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var old=s.States;var oldPreview=s.VisualPreview;var ids=old.Select(f=>f.Id).ToHashSet();s.States=show.Fixtures.Where(f=>ids.Contains(f.Id)).Select(f=>f.Copy()).ToList();s.VisualPreview=laserPreview.Copy();byte? oldNk=s.NexusKitchen,oldNm=s.NexusMobile;CaptureNexusScene(s);if(!SaveNow()){s.States=old;s.NexusKitchen=oldNk;s.NexusMobile=oldNm;s.VisualPreview=oldPreview;return;}if(SceneInUse(s)&&client!=null&&link!=null&&currentTrackId!="")RequestRebuild(false);RenderScenes();}
 void RenderScenes(){RefreshMusicScenes();scenePanel.Children.Clear();foreach(var s in show.Scenes){var row=new DockPanel();var del=Ui.Btn("×",()=>{if(SceneInUse(s)){MessageBox.Show("Il look è associato a una sezione musicale o transizione. Rimuovi prima l’associazione nelle impostazioni Pulse Music.");return;}if(MessageBox.Show(this,"Eliminare il look?","Scene",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;int i=show.Scenes.IndexOf(s);show.Scenes.Remove(s);if(!SaveNow())show.Scenes.Insert(i,s);RenderScenes();});DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);row.Children.Add(Ui.Btn((s.Key==""?"":$"[{s.Key}] ")+s.Name+" · richiama",()=>RecallScene(s),"#38516C"));
 var chips=new WrapPanel();foreach(var look in s.States){var chip=new Border{Width=22,Height=11,Margin=new(2),CornerRadius=new(3),Background=Ui.B(look.Color),ToolTip=look.Name+" · "+look.Intensity+"%"};chips.Children.Add(chip);}
 scenePanel.Children.Add(Ui.Card(Ui.Stack(Ui.T($"{s.States.Count} luci"+(SceneInUse(s)?" · associato alla regia":" · look live"),11,"#AABBD4"),chips,row,Ui.Btn("Aggiorna look dalle stesse luci",()=>UpdateSavedLook(s)))));}}
 // Text editing and open selectors retain their normal keyboard behavior.
 static bool ShortcutInputReserved(DependencyObject? element){
     while(element!=null){
         if(element is TextBoxBase or PasswordBox)return true;
         if(element is ComboBox combo&&(combo.IsDropDownOpen||combo.IsEditable))return true;
         element=element is Visual or System.Windows.Media.Media3D.Visual3D
             ? VisualTreeHelper.GetParent(element)??LogicalTreeHelper.GetParent(element)
             : LogicalTreeHelper.GetParent(element);
     }
     return false;
 }
 void KeyPressed(object sender,KeyEventArgs e){if(e.Key==Key.F8&&!e.IsRepeat&&!ShortcutInputReserved(Keyboard.FocusedElement as DependencyObject)){OpenOperatorMonitor();e.Handled=true;return;}if(e.Key==Key.Escape){ReleaseNexusKeys();nexusLink?.Blackout();StopMusicSafely("BLACKOUT ESC");e.Handled=true;return;}if(e.IsRepeat||ShortcutInputReserved(Keyboard.FocusedElement as DependencyObject) || Keyboard.Modifiers!=ModifierKeys.None)return;string k=e.Key.ToString();if(k.Length==2&&k[0]=='D'&&char.IsDigit(k[1]))k=k[1..];else if(k.StartsWith("NumPad")&&k.Length==7&&char.IsDigit(k[6]))k=k[6..];if(DispatchShortcut(k,true))e.Handled=true;}
    static string ShortcutKeyName(Key k){string s=k.ToString();return s.Length==2&&s[0]=='D'&&char.IsDigit(s[1])?s[1..]:s.StartsWith("NumPad")&&s.Length==7&&char.IsDigit(s[6])?s[6..]:s;}
    static bool IsShortcutKeyDown(string key)=>Enum.GetValues<Key>().Where(k=>ShortcutKeyName(k)==key).Any(k=>Keyboard.IsKeyDown(k));
    void KeyReleased(object sender,KeyEventArgs e){string key=ShortcutKeyName(e.Key);if(heldStrobeKey==key){ReleaseHeldStrobe();e.Handled=true;}if(ReleaseNexusKey(key))e.Handled=true;}
 void Group(Func<Fixture,bool> filter){var ids=show.Fixtures.Where(filter).Select(f=>f.Id).ToArray();if(ids.Length==0){MessageBox.Show("Il gruppo non contiene dispositivi. Selezione precedente mantenuta.");return;}selected.Clear();foreach(var id in ids)selected.Add(id);deckScope.SelectedIndex=0;Refresh();}
 void PureTest(){ambientActive=false;idleBase.Clear();DisarmStrobe();if(selected.Count!=1){MessageBox.Show("Seleziona una sola luce.");return;}StopPreset();auto=false;foreach(var f in show.Fixtures){f.Intensity=0;f.Ring=0;f.White=0;f.Mode="Manuale";}var target=show.Fixtures.First(f=>selected.Contains(f.Id));target.SetColor("#FF0000");target.Intensity=15;Refresh();}

}
