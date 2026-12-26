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
 byte[] DesiredFrame()=>WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false,StrobeCommands()));
 void Push(){if(output==null)return;try{if(dmxMuted){output.Update(DmxUniverse.Frame(show.Fixtures,true,false));return;}bool wasManual=ManualStrobeActive();var cmds=StrobeCommands();var normal=DmxUniverse.Frame(show.Fixtures,blackout,false);
 var live=cmds.Count==0&&!laserOut.IsEnabled?normal:WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false,cmds));
 double lease=400;
 if(cmds.Count>0&&manualStrobeStart>=0&&wasManual)
    lease=Math.Clamp(manualStrobeDuration*1000-System.Diagnostics.Stopwatch.GetElapsedTime(manualStrobeStart).TotalMilliseconds,0,400);
 output.Update(live,cmds.Count==0&&!laserOut.IsEnabled?null:normal,cmds.Count>0,lease);}catch(Exception e){DisconnectDmx();status.Text="DMX ERROR: "+e.Message;}}
 void Disarm(){nexusLink?.Blackout();ambientActive=false;idleBase.Clear();DisarmLaser();ResetBridge();DisarmAccents();DisarmPulses();DisarmStrobe();var d=output;output=null;StopPreset();auto=false;allowMotion=false;blackout=true;blackButton.Content="▶  RIPRISTINA";bool ok=true;if(d!=null){try{ok=d.Stop(DmxUniverse.Frame(show.Fixtures,true,false));}catch{ok=false;d.Dispose();}}status.Text=ok?"PREVIEW  /  OUTPUT OFF":"DMX ERROR / blackout non confermato";txStatus.Text="TX —";PaintStage();}
 void Monitor(){var dialog=new Window{Title="PulseLight • Monitor DMX",Width=700,Height=600,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.B("#121827"),Foreground=Ui.B("#F4F4FC")};var readout=Ui.T("",13,"#DCE5F8");readout.FontFamily=new FontFamily("Consolas");var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};void Update(){var d=output;var desired=DesiredFrame();var sent=d?.LastSent;var lines=new List<string>{d==null?"PREVIEW — nessun segnale fisico":d.Statistics,"Valori richiesti / ultimo frame consegnato al driver:","Non è una lettura dei dati sulla linea DMX.",""};foreach(var f in show.Fixtures){int n=DmxUniverse.Width(f);lines.Add($"{f.Name}  [{f.Address:000}–{f.Address+n-1:000}]");lines.Add("REQ  "+string.Join(" ",desired.Skip(f.Address).Take(n).Select(v=>v.ToString("000"))));if(sent!=null)lines.Add("TX   "+string.Join(" ",sent.Skip(f.Address).Take(n).Select(v=>v.ToString("000"))));lines.Add("");}readout.Text=string.Join(Environment.NewLine,lines);}timer.Tick+=(_,_)=>Update();dialog.Closed+=(_,_)=>timer.Stop();var panel=new DockPanel{Margin=new(12)};var save=Ui.Btn("Salva rapporto sul Desktop",()=>{try{Update();string report=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),"PulseLight-DMX-DIAGNOSTICA.txt");File.WriteAllText(report,DateTime.Now.ToString("s")+Environment.NewLine+readout.Text);MessageBox.Show(report,"Rapporto salvato");}catch(Exception ex){MessageBox.Show(ex.Message);}});DockPanel.SetDock(save,Dock.Top);panel.Children.Add(save);panel.Children.Add(new ScrollViewer{Content=Ui.Card(readout),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});dialog.Content=panel;Update();timer.Start();dialog.ShowDialog();}

 bool dmxMuted=true;
 void DisconnectDmx(){
    var device=output;output=null;dmxMuted=true;
    DisarmLaser();DisarmStrobe();DisarmAccents();DisarmPulses();allowMotion=false;
    bool stopped=device?.Stop(DmxUniverse.Frame(show.Fixtures,true,false))??true;
    status.Text=stopped?"DMX scollegato":"DMX scollegato / blackout non confermato";txStatus.Text="TX —";
 }
 void Hardware(){
    var dialog=new Window{Title="USB-DMX",Width=470,SizeToContent=SizeToContent.Height,Owner=this,
        WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.B("#121827")};
    var panel=new StackPanel{Margin=new(20)};dialog.Content=panel;
    panel.Children.Add(Ui.T("USB-DMX · Open DMX / FTDI",20,"#B7A7FF",true));
    if(output!=null){
        panel.Children.Add(Ui.T("Porta "+portBox.Text+" · "+output.Statistics,13));
        panel.Children.Add(Ui.Btn(dmxMuted?"Attiva uscita DMX":"Blackout solo DMX",()=>{
            dmxMuted=!dmxMuted;if(dmxMuted)StopManualStrobe();Push();status.Text=dmxMuted?"DMX collegato / blackout":"DMX attivo";dialog.Close();
        }));
        panel.Children.Add(Ui.Btn("Scollega USB-DMX",()=>{DisconnectDmx();dialog.Close();}));
    }else{
        var ports=new ComboBox{IsEditable=true};
        void Enumerate(){var prior=ports.Text;try{var names=System.IO.Ports.SerialPort.GetPortNames().OrderBy(x=>x).ToArray();
            ports.ItemsSource=names;ports.Text=names.Contains(prior)?prior:names.FirstOrDefault()??prior;
        }catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Porte COM");}}
        Enumerate();panel.Children.Add(Ui.T("Porta COM della chiavetta",13));panel.Children.Add(ports);
        panel.Children.Add(Ui.Btn("Aggiorna porte",Enumerate));
        var rate=new ComboBox{ItemsSource=new[]{15,20,25},SelectedItem=25};panel.Children.Add(Ui.T("Frequenza DMX (Hz)",13));panel.Children.Add(rate);
        panel.Children.Add(Ui.T("Verifica indirizzi e spazio libero per le teste mobili prima di attivare l’uscita.",12));
        bool opening=false;dialog.Closing+=(_,e)=>{if(opening)e.Cancel=true;};
        panel.Children.Add(Ui.Btn("Collega in blackout DMX",async ()=>{
            try{DmxUniverse.Validate(show.Fixtures);string port=ports.Text.Trim();
                if(port.Length==0){MessageBox.Show(dialog,"Seleziona la porta della chiavetta.");return;}
                if(opening)return;
                opening=true;panel.IsEnabled=false;
                var dark=DmxUniverse.Frame(show.Fixtures,true,false);int hz=(int)rate.SelectedItem;
                try{output=await System.Threading.Tasks.Task.Run(()=>new DmxOutput(port,dark,hz));dmxMuted=true;
                    // A preview cannot authorize a newly connected physical device.
                    DisarmStrobe();DisarmLaser();DisarmAccents();DisarmPulses();allowMotion=false;
                    UpdateSessionReadout();}
                finally{opening=false;panel.IsEnabled=true;}
                portBox.Text=port;status.Text="DMX collegato / blackout";dialog.Close();Hardware();
            }catch(Exception ex){MessageBox.Show(ex.Message,"USB-DMX");}
        }));
    }
    dialog.ShowDialog();
 }
}
