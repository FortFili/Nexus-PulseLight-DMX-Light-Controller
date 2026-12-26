using System.Windows;
using System.Windows.Controls;
namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly TextBlock sessionReadout=Ui.T("SESSIONE / NON ARMATA",11,"#AABBD4",true);
    readonly TextBlock sessionHeaderReadout=Ui.T("SESSIONE / NON ARMATA",11,"#AABBD4",true);
    readonly CheckBox sessionMotion=Toggle("Movimento",false),sessionStrobe=Toggle("Strobo",false),sessionAccent=Toggle("Accenti",false),sessionPulse=Toggle("Pulse",false);
    bool sessionUiSync;Button? sessionRegiaButton;
    UIElement BuildSessionBar(){
        var controls=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        var permissions=new WrapPanel{Margin=new Thickness(0,3,0,4)};
        var performance=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        var bar=Ui.Stack(permissions,controls,performance);
        sessionRegiaButton=Ui.Btn("Avvia regia",ToggleMusic,"#5340A6");performance.Children.Add(sessionRegiaButton);
        controls.Children.Add(Ui.Btn("Arma preferenze DMX",()=>{ArmMusicPreferences();UpdateSessionReadout();},"#38516C"));
        controls.Children.Add(Ui.Btn("Disarma effetti DMX",()=>{DisarmStrobe();DisarmAccents();DisarmPulses();DisarmLaser();allowMotion=false;UpdateSessionReadout();Push();},"#74543B"));
        controls.Children.Add(Ui.Btn("Gestisci armo ESP",()=>OpenSystemSettings("NEXUS · Sicurezza"),"#28584F"));
        void Bind(CheckBox box,string name,Func<bool> preferred,Action<bool> setPreferred,Action<bool> apply){
            box.Margin=new Thickness(7,6,7,6);permissions.Children.Add(box);
            box.Checked+=(_,_)=>{if(sessionUiSync)return;if(blackout){ShortcutNotice("Ripristina il blackout: "+name);UpdateSessionReadout();return;}if(output!=null&&MessageBox.Show(this,"Confermi profilo e condizioni fisiche verificate per "+name+"? Non usare lampeggiamenti con persone fotosensibili.","Armo sessione",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){UpdateSessionReadout();return;}if(blackout){UpdateSessionReadout();return;}if(!preferred())setPreferred(true);apply(true);UpdateSessionReadout();};
            box.Unchecked+=(_,_)=>{if(sessionUiSync)return;apply(false);UpdateSessionReadout();Push();};
        }
        Bind(sessionMotion,"movimento",()=>show.Music.MotionPreferred,v=>{show.Music.MotionPreferred=v;if(scoreMotionToggle!=null)scoreMotionToggle.IsChecked=v;},v=>allowMotion=v);
        Bind(sessionStrobe,"strobo",()=>show.Music.StrobePreferred,v=>{show.Music.StrobePreferred=v;strobeEnabled.IsChecked=v;},v=>{if(v)strobeArmed=true;else DisarmStrobe();});
        Bind(sessionAccent,"accenti",()=>show.Music.AccentPreferred,v=>{show.Music.AccentPreferred=v;accentEnabled.IsChecked=v;},v=>{if(v)accentArmed=true;else DisarmAccents();});
        Bind(sessionPulse,"pulse",()=>show.Music.PulsePreferred,v=>{show.Music.PulsePreferred=v;pulseEnabled.IsChecked=v;},v=>{if(v)pulseArmed=true;else DisarmPulses();});
        performance.Children.Add(Ui.Btn("STROBO DMX · impulso",StartManualStrobe,"#38516C"));
        performance.Children.Add(Ui.Btn("Ferma impulso",StopStrobeButton,"#78405C"));
        if(laserArm!=null)permissions.Children.Add(laserArm);
        UpdateSessionReadout();var card=Ui.Card(Ui.Stack(sessionReadout,bar),"#152237");card.Padding=new Thickness(10,5,10,2);card.Margin=new Thickness(0,0,0,8);return new Expander{
            Header=sessionHeaderReadout,Content=card,IsExpanded=false,
            Foreground=Ui.B("#B8C6D9"),Background=Ui.B("#101D2D"),
            Margin=new Thickness(0,0,0,7),ToolTip="Apri per autorizzare movimento, strobo, accenti e pulse della sessione"
        };
    }
    void UpdateSessionReadout(){
        sessionUiSync=true;
        try{sessionMotion.IsChecked=allowMotion&&show.Music.MotionPreferred;sessionStrobe.IsChecked=strobeArmed&&show.Music.StrobePreferred;sessionAccent.IsChecked=accentArmed&&show.Music.AccentPreferred;sessionPulse.IsChecked=pulseArmed&&show.Music.PulsePreferred;}
        finally{sessionUiSync=false;}
        if(sessionRegiaButton!=null)sessionRegiaButton.Content=auto?"Regia attiva · stop":"Avvia regia";
        sessionReadout.Text=$"SESSIONE · {(output==null?"ANTEPRIMA":dmxMuted?"DMX IN BLACKOUT":"DMX ATTIVO")} · MOV {(allowMotion&&show.Music.MotionPreferred?"ON":"OFF")} · STROBO {(strobeArmed&&show.Music.StrobePreferred?"ON":"OFF")} · ACCENTI {(accentArmed&&show.Music.AccentPreferred?"ON":"OFF")} · PULSE {(pulseArmed&&show.Music.PulsePreferred?"ON":"OFF")} · LASER {(laserOut.IsEnabled?"ON":"OFF")}";
        sessionHeaderReadout.Text=sessionReadout.Text;
    }
}
