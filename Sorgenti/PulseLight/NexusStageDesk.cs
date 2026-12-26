using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    static readonly string[] NexusColors={"#A76FF0","#E14F64","#53C68B","#A76FF0","#E14F64","#4C9CEB"};
    // The five NEXUS objects are real stage items. Their normalized positions
    // are stored in the SHOW; resizing the window never changes the layout.
    int paintedNexusMasks=-1;
    void AddNexusStage(double w,double h){
        paintedNexusMasks=-1;
        nexusStageLamps.Clear();nexusStageMobile.Clear();nexusStageFog=null;
        nexusStageItems.Clear();
        nexusLastStageW=w;nexusLastStageH=h;
        if(w<270||h<185)return;
        var mobileColors=new[]{"#E14F64","#4C9CEB","#4C9CEB","#A76FF0"};
        foreach(string id in NexusStageLayout.Ids){
            bool fog=id=="F",mobile=id=="M";
            int bank=fog||mobile?-1:int.Parse(id[1..])-1;
            double bw=fog?62:mobile?132:115;
            double bh=fog?47:mobile?62:70;
            var panel=new Border{
                Width=bw,Height=bh,Background=Ui.B(fog?"#2A2433":mobile?"#14343C":"#19283B"),
                BorderBrush=Ui.B(selectedNexus==id?"#BDA5FF":fog?"#B683BC":"#57748E"),
                BorderThickness=new(selectedNexus==id?2.5:1),CornerRadius=new(8),
                Cursor=edit?System.Windows.Input.Cursors.SizeAll:System.Windows.Input.Cursors.Hand,
                ToolTip=$"{show.NexusLabels[id]} · orientamento {show.NexusStage[id].RotationDeg}° · {(edit?"Trascina per spostare":"Clicca per aprire i controlli")}",
                RenderTransformOrigin=new System.Windows.Point(.5,.5),
                RenderTransform=new RotateTransform(show.NexusStage[id].RotationDeg)};
            var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            var title=Ui.T(show.NexusLabels[id],10,fog?"#F6C8E8":"#E6F1FF",true);
            title.HorizontalAlignment=HorizontalAlignment.Center;title.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;
            title.MaxWidth=bw-8;
            content.Children.Add(title);
            var lights=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            if(fog){
                var bulb=new Border{Width=36,Height=12,CornerRadius=new(3),Margin=new(0,5,0,0),
                    Background=Ui.B("#442D45"),BorderBrush=Ui.B("#BE81B5"),BorderThickness=new(1)};
                lights.Children.Add(bulb);nexusStageFog=bulb;
            }else if(mobile){
                for(int i=0;i<4;i++){
                    var light=new Ellipse{Width=17,Height=17,Margin=new(4,7,4,0),
                        Fill=Ui.B("#263544"),Stroke=Ui.B(mobileColors[i]),StrokeThickness=1};
                    lights.Children.Add(light);nexusStageMobile.Add(light);
                }
            }else{
                for(int j=0;j<2;j++){
                    int channel=bank*2+j;
                    var lamp=new Ellipse{Width=22,Height=22,Margin=new(10,7,10,0),
                        Fill=Ui.B("#283145"),Stroke=Ui.B(NexusColors[channel]),StrokeThickness=1};
                    lights.Children.Add(lamp);nexusStageLamps.Add(lamp);
                }
            }
            content.Children.Add(lights);panel.Child=content;
            var pos=show.NexusStage[id];
            double x=22+pos.X*Math.Max(1,w-bw-44),y=14+pos.Y*Math.Max(1,h-bh-28);
            Canvas.SetLeft(panel,x);Canvas.SetTop(panel,y);Canvas.SetZIndex(panel,selectedNexus==id?15:7);
            string localId=id;
            panel.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                selectedNexus=localId;
                if(edit){
                    nexusDraggingId=localId;nexusStageWasDragged=false;
                    var pt=e.GetPosition(stage);dragOffset=new(pt.X-x,pt.Y-y);
                    stage.CaptureMouse();
                }else{RenderStage();ShowNexusInspector(localId);}
            };
            panel.MouseWheel+=(_,e)=>{
                if(!edit||(System.Windows.Input.Keyboard.Modifiers&System.Windows.Input.ModifierKeys.Shift)==0)return;
                var point=show.NexusStage[localId];
                point.RotationDeg=(point.RotationDeg+(e.Delta>0?15:345))%360;
                panel.RenderTransform=new RotateTransform(point.RotationDeg);
                e.Handled=true;SaveNow();
            };
            stage.Children.Add(panel);nexusStageItems[id]=panel;
        }
        PaintNexusStage();
    }
    void MoveNexusStage(System.Windows.Point point){
        if(nexusDraggingId==null)return;
        var id=nexusDraggingId;
        double bw=id=="F"?62:id=="M"?132:115;
        double bh=id=="F"?47:id=="M"?62:70;
        var pos=show.NexusStage[id];
        double x=Math.Clamp((point.X-dragOffset.X-22)/Math.Max(1,nexusLastStageW-bw-44),0,1);
        double y=Math.Clamp((point.Y-dragOffset.Y-14)/Math.Max(1,nexusLastStageH-bh-28),0,1);
        if(Math.Abs(pos.X-x)+Math.Abs(pos.Y-y)<.00001)return;
        pos.X=x;pos.Y=y;nexusStageWasDragged=true;
        if(nexusStageItems.TryGetValue(id,out var element)){
            Canvas.SetLeft(element,22+x*Math.Max(1,nexusLastStageW-bw-44));
            Canvas.SetTop(element,14+y*Math.Max(1,nexusLastStageH-bh-28));
        }
    }
    void ResetNexusLayout(){
        show.NexusStage=NexusStageLayout.Defaults();
        selectedNexus=null;
        RenderStage();SaveNow();
    }
    void ShowNexusInspector(string id){
        if(!NexusStageLayout.Ids.Contains(id))return;
        selectedNexus=id;
        var nameBox=Ui.Box(show.NexusLabels[id]);
        var body=Ui.Stack(
            Ui.T("DISPOSITIVO / "+id,12,"#79DCC1",true),
            Ui.T(show.NexusLabels[id],21,"#F1F4FF",true),
            Ui.T(id=="F"?"ESP-CUCINA · CH7 · Comando remoto fumo":
                 id=="M"?"ESP-MOBILE · CH1 · Quattro lampadine sullo stesso relè":
                 $"ESP-CUCINA · CH{(int.Parse(id[1..])-1)*2+1}–CH{(int.Parse(id[1..])-1)*2+2}",12,"#AFC4D8"),
            Ui.T("Nome visualizzato nel palco",12),nameBox,
            Ui.Btn("Salva nome",()=>{
                var text=nameBox.Text.Trim();if(text.Length==0||text.Length>40){MessageBox.Show("Il nome deve contenere 1–40 caratteri.");return;}
                show.NexusLabels[id]=text;if(SaveNow()){RenderStage();ShowNexusInspector(id);}
            },"#38516C"),
            Ui.T("Il layout si cambia con Modifica layout. La rotazione modifica solo il simbolo sul palco, non gli angoli delle teste DMX.",11,"#9CB6D4")
        );
        AddNexusRotationEditor(body,id);
        if(id!="F"){
            var enabled=new CheckBox{Content="Includi nella regia musicale",IsChecked=show.NexusParticipation.GetValueOrDefault(id,true),
                Foreground=Ui.B("#E3E9F7"),Margin=new(0,12,0,8)};
            enabled.Checked+=(_,_)=>{show.NexusParticipation[id]=true;SaveNow();};
            enabled.Unchecked+=(_,_)=>{show.NexusParticipation[id]=false;SaveNow();};
            body.Children.Add(enabled);
            body.Children.Add(Ui.Btn("Accendi / spegni in MANUALE",()=>{
                if(blackout||auto||nexusLink==null){MessageBox.Show("Comando disponibile solo in manuale, con NEXUS connesso e senza blackout.");return;}
                nexusManualMode=true;
                if(id=="M"){nexusLink.StopLiveEffect(NexusNode.Mobile);nexusManualMobile^=1;}
                else{nexusLink.StopLiveEffect(NexusNode.Cucina);int bank=int.Parse(id[1..])-1;nexusManualKitchen^=(byte)(3<<(bank*2));}
            },"#275C56"));
        }else{
            body.Children.Add(Ui.T("Il fumo non parte selezionando il disegno. La conferma e la configurazione sono nella sezione Impostazioni NEXUS / Fumo.",12,"#EEBECF"));
        }
        if(id!="F"){
            var singles=Ui.Stack(Ui.T("CONTROLLO REALE / LUCI SINGOLE",13,"#7FE7CA",true),
                Ui.T("Solo manuale, ESP online e armato. I pulsanti non modificano la regia DMX né CH7/CH8.",11,"#AFC4D8"));
            int[] channels=id=="M"?[0]:Enumerable.Range((int.Parse(id[1..])-1)*2,2).ToArray();
            foreach(int channel in channels){
                bool isMobile=id=="M";
                string title=isMobile?"Gruppo MOBILE CH1":$"CUCINA CH{channel+1}";
                byte channelMask=(byte)(1<<channel);
                singles.Children.Add(Ui.Btn(title+" · ON/OFF",()=>{
                    var link=nexusLink;var node=isMobile?NexusNode.Mobile:NexusNode.Cucina;
                    if(link==null||auto||blackout||!link.Status(node).Armed)return;
                    link.StopLiveEffect(node);nexusSceneUntil=0;nexusManualMode=true;
                    if(isMobile)nexusManualMobile^=1;else nexusManualKitchen^=channelMask;
                    NexusTick();
                },"#275C56"));
                singles.Children.Add(Ui.Btn(title+" · FLASH / STOP",()=>{
                    var link=nexusLink;var node=isMobile?NexusNode.Mobile:NexusNode.Cucina;
                    if(link==null||auto||blackout||!nexusOptions.Enabled||!link.Status(node).Armed)return;
                    if(link.EffectRunning(node))link.StopLiveEffect(node);
                    else link.StartLiveEffect(node,NexusPattern.FlashDrop,ConfiguredNexusSpeed(node),
                        isMobile?(byte)1:channelMask);
                    nexusSceneUntil=0;
                },"#38516C"));
            }
            var inspectExpand=new Expander{Header="Singole luci / effetti ESP",IsExpanded=true,
                Foreground=Ui.B("#D0E6FF"),Content=singles,Margin=new(0,8,0,8)};
            body.Children.Add(inspectExpand);
        }
        body.Children.Add(Ui.Btn(id=="F"?"Impostazioni fumo / CH7":"Effetti ESP e velocità in millisecondi",
            ()=>OpenSystemSettings(id=="F"?"NEXUS · Fumo":"NEXUS · Luci"),"#38516C"));
        body.Children.Add(Ui.Btn("Apri impostazioni NEXUS",()=>OpenSystemSettings("NEXUS / ESP32"),"#38516C"));
        deskHeading.Text="PALCO / DISPOSITIVO NEXUS";
        deskBody.Content=new ScrollViewer{Content=Ui.Card(body,"#142136"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    void PaintNexusStage(){
        var c=nexusLink?.Status(NexusNode.Cucina)??new NexusStatus();
        var m=nexusLink?.Status(NexusNode.Mobile)??new NexusStatus();
        int masks=(c.Online&&c.Armed?c.Mask:0)|((m.Online&&m.Armed?m.Mask:0)<<8);
        if(paintedNexusMasks==masks)return;
        paintedNexusMasks=masks;
        for(int i=0;i<nexusStageLamps.Count;i++){
            var lit=c.Online&&c.Armed&&((c.Mask&(1<<i))!=0);
            nexusStageLamps[i].Fill=Ui.B(lit?NexusColors[i]:"#283145");
            nexusStageLamps[i].Opacity=lit?1:.7;
        }
        for(int i=0;i<nexusStageMobile.Count;i++){
            var lit=m.Online&&m.Armed&&(m.Mask&1)!=0;
            nexusStageMobile[i].Fill=Ui.B(lit?new[]{"#E14F64","#4C9CEB","#4C9CEB","#A76FF0"}[i]:"#263544");
        }
        if(nexusStageFog!=null)nexusStageFog.Background=Ui.B(c.Online&&(c.Mask&64)!=0?"#9C5C9B":"#323046");
    }

}
