using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PulseLight;

// A single configuration window with navigation split by protocol and task.
// Live controls and hardware configuration are never mixed in one scroll pane.
sealed partial class ConsoleWindow {
    Window? systemSettingsWindow;
    readonly Dictionary<string,UIElement> nexusSettingsSections=new();

    void OpenSystemSettings(string initialSection="Panoramica"){
        if(systemSettingsWindow!=null){systemSettingsWindow.Activate();return;}
        var dialog=new Window{
            Title="PULSE / NEXUS · Configurazione",Owner=this,
            Width=1120,Height=790,MinWidth=860,MinHeight=570,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Ui.B("#0B1422"),Foreground=Ui.B("#E8F0FB"),
            FontFamily=new FontFamily("Segoe UI"),ShowInTaskbar=false
        };
        systemSettingsWindow=dialog;
        try{dialog.Icon=Icon;}catch{}
        var shell=new Grid{Margin=new Thickness(16)};
        shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        Ui.At(shell,Ui.Stack(
            Ui.T("CONFIGURAZIONE / SISTEMI",24,"#EDF5FF",true),
            Ui.T("Regia unica · impostazioni indipendenti · armamento fisico esplicito",12,"#A8C2D3")),0);
        var split=new Grid{Margin=new Thickness(0,14,0,10)};
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(238)});
        split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        Ui.At(shell,split,1);
        var nav=new StackPanel{Margin=new Thickness(0,0,13,0)};
        Ui.At(split,new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},0,0);
        var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        Ui.At(split,Ui.Card(host,"#111F31"),0,1);
        var pages=new Dictionary<string,UIElement>();
        var buttons=new Dictionary<string,Button>();

        UIElement Info(string title,string text)=>new ScrollViewer{Content=Ui.Stack(
            Ui.T(title,22,"#7FE7CA",true),Ui.T(text,13,"#B7C7DA")),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var overview=Ui.Stack(
            Ui.T("SISTEMA UNIFICATO",23,"#7FE7CA",true),
            Ui.T("La regia e il timecode appartengono a PulseLight. I due sistemi di uscita restano isolati.",13,"#C7D5E4"),
            Ui.Card(Ui.Stack(Ui.T("PULSELIGHT / DMX",17,"#BDAAFF",true),
                Ui.T("Fixture RGB e teste, routing, patch, limitazioni, scene e strobo DMX.",12),
                Ui.Btn("Apri patch DMX",()=>ShowSection("DMX · Patch"),"#3D3A69")),"#18293B"),
            Ui.Card(Ui.Stack(Ui.T("NEXUS / ESP32",17,"#7FE7CA",true),
                Ui.T("Cassoni, mobile, fumo CH7 e uscite extra CH8/CH2. Nessuno strobo DMX è inviato ai relè.",12),
                Ui.Btn("Apri NEXUS",()=>ShowSection("NEXUS · Rete"),"#28514F")),"#18293B"),
            Ui.T("Sul palco: clic per selezionare, 'Modifica layout' per trascinare. La rotazione grafica si regola nell'inspector del dispositivo.",12,"#AFC4D8"));
        pages["Panoramica"]=new ScrollViewer{Content=overview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        pages["DMX · Patch"]=patchPage??Info("PATCH DMX","Pagina non ancora inizializzata");
        pages["DMX · Calibrazione"]=orientationPage??Info("CALIBRAZIONE","Pagina non ancora inizializzata");
        pages["DMX · Moduli"]=laserPage??Info("MODULI DMX","Pagina non ancora inizializzata");
        pages["DMX · Scorciatoie"]=shortcutPage??Info("SCORCIATOIE","Pagina non ancora inizializzata");
        pages["DMX · Gruppi"]=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=Ui.Stack(
            Ui.T("GRUPPI E RUOLI DMX",22,"#BDAAFF",true),
            Ui.T("Assegna gruppi fisici e ruoli alle fixture DMX. Questa funzione non modifica gli indirizzi NEXUS.",12),
            Ui.Btn("Modifica routing e gruppi",CustomRouting,"#38516C"),
            Ui.Btn("Gruppi A / B e specchio",ConfigureGroups,"#38516C"))};

        // The existing NEXUS TabControl is only a construction helper. Transfer
        // each page once to the unified navigator; reusing one control in two
        // WPF parents would otherwise throw at runtime.
        if(nexusSettingsSections.Count==0&&nexusSettingsPage is TabControl nexusTabs){
            foreach(var value in nexusTabs.Items){
                if(value is not TabItem tab||tab.Content is not UIElement page)continue;
                string key=tab.Header?.ToString()??"";
                tab.Content=null;
                nexusSettingsSections[key]=page;
            }
        }
        foreach(var (label,key) in new[]{
            ("Rete / abbinamento","NEXUS · Rete"),
            ("Configura Wi-Fi","NEXUS · Wi-Fi"),
            ("Parametri schede","NEXUS · Schede"),
            ("Firmware / OTA","NEXUS · OTA"),
            ("Luci / regia","NEXUS · Luci"),
            ("Fumo / CH7","NEXUS · Fumo"),
            ("Sicurezza / extra","NEXUS · Sicurezza")}){
            pages[key]=nexusSettingsSections.TryGetValue(label,out var page)
                ? page : Info(label,"Pagina NEXUS non disponibile");
        }
        var pulse=Ui.Stack(
            Ui.T("PULSE MUSIC · CONNESSIONE",22,"#BDAAFF",true),
            Ui.T("Un solo orologio musicale: PulseLight riceve le informazioni del player e prepara le partiture.",12),
            Ui.T("Indirizzo API locale",12),pulseAddress,
            Ui.T("Token API (solo memoria di sessione)",12),token,
            Ui.Btn("Incolla token dagli appunti",()=>{
                try{token.Password=Clipboard.GetText().Trim();}
                catch{MessageBox.Show(dialog,"Appunti non disponibili.","Pulse Music");}
            },"#38516C"),
            Ui.Btn("Connetti Pulse Music",Connect,"#5340A6"),
            Ui.Btn("Disconnetti",Disconnect),
            Ui.T("Le credenziali non vengono salvate nel file dello show.",11,"#E6C28A"));
        pages["Musica · Pulse Music"]=new ScrollViewer{Content=pulse,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        pages["Musica · Regia"]=musicSettingsPage??Info("REGIA","Regia non inizializzata");
        TextBlock LiveText(TextBlock source){
            var view=Ui.T("",12);
            view.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){
                Source=source,Mode=System.Windows.Data.BindingMode.OneWay});
            return view;
        }
        pages["Sistema · Diagnostica"]=new ScrollViewer{Content=Ui.Stack(
            Ui.T("DIAGNOSTICA / OUTPUT",22,"#7FE7CA",true),
            Ui.T("Stato mostrato dall'ultimo pacchetto ricevuto. Un comando richiesto non è una commutazione confermata.",12),
            LiveText(nexusStatus),LiveText(txStatus),
            Ui.Btn("Leggi stato ESP",()=>{
                var c=nexusLink?.Status(NexusNode.Cucina);var m=nexusLink?.Status(NexusNode.Mobile);
                MessageBox.Show(dialog,DescribePeer("ESP-CUCINA",c)+"\n"+DescribePeer("ESP-MOBILE",m),"NEXUS");
            },"#28514F"),
            Ui.Btn("Apri monitor DMX",Monitor),
            Ui.Btn("Salva show",Save,"#5340A6"))};

        void ShowSection(string key){
            // Legacy callers are mapped to the new, explicit sub-categories.
            key=key switch{
                "NEXUS / ESP32"=>"NEXUS · Rete",
                "PulseLight / DMX"=>"DMX · Patch",
                "Pulse Music"=>"Musica · Pulse Music",
                "Regia / preferenze"=>"Musica · Regia",
                "Diagnostica"=>"Sistema · Diagnostica",
                _=>key
            };
            if(!pages.TryGetValue(key,out var content)){key="Panoramica";content=pages[key];}
            host.Content=content;
            foreach(var button in buttons)
                button.Value.Background=Ui.B(button.Key==key?"#5948A6":"#24334B");
            if(key=="DMX · Patch")SyncPatchBoxes();
            if(key=="DMX · Calibrazione")RefreshOrientation();
            if(key=="DMX · Scorciatoie"){RefreshShortcuts();LoadShortcutEditor();}
        }
        void Category(string title,params (string Name,string Key)[] entries){
            var head=Ui.T(title,11,"#88B4CC",true);head.Margin=new Thickness(8,15,0,4);nav.Children.Add(head);
            foreach(var entry in entries){
                var name=entry.Key;
                var b=Ui.Btn(entry.Name,()=>ShowSection(name));b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.MinHeight=36;b.Margin=new Thickness(0,2,0,2);
                nav.Children.Add(b);buttons[name]=b;
            }
        }
        Category("PANORAMICA",("Stato impianto","Panoramica"));
        Category("PULSELIGHT / DMX",("Patch e indirizzi","DMX · Patch"),
            ("Fixture e calibrazione","DMX · Calibrazione"),("Gruppi e ruoli","DMX · Gruppi"),
            ("Moduli e dispositivi","DMX · Moduli"),("Scorciatoie","DMX · Scorciatoie"));
        Category("NEXUS / ESP32",("Rete e abbinamento","NEXUS · Rete"),
            ("Configura reti Wi-Fi","NEXUS · Wi-Fi"),
            ("Parametri e microfono","NEXUS · Schede"),
            ("Firmware / OTA","NEXUS · OTA"),
            ("Velocità e partecipazione","NEXUS · Luci"),("Fumo · CH7","NEXUS · Fumo"),
            ("Sicurezza ed extra","NEXUS · Sicurezza"));
        Category("MUSICA",("Pulse Music","Musica · Pulse Music"),("Regia e timing","Musica · Regia"));
        Category("SISTEMA",("Diagnostica","Sistema · Diagnostica"));
        var footer=new DockPanel{Margin=new Thickness(0,3,0,0)};
        var note=Ui.T("Output disarmato finché non viene autorizzato per il sistema specifico.",11,"#A6C3D0");
        DockPanel.SetDock(note,Dock.Left);footer.Children.Add(note);
        var close=Ui.Btn("Chiudi",dialog.Close,"#38516C");
        DockPanel.SetDock(close,Dock.Right);footer.Children.Add(close);
        Ui.At(shell,footer,2);
        dialog.Content=shell;
        dialog.Closed+=(_,_)=>{
            host.Content=null;
            // These two controls live for the whole application session.
            pulse.Children.Remove(pulseAddress);pulse.Children.Remove(token);
            systemSettingsWindow=null;
        };
        ShowSection(initialSection);
        if (Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE") == "1") {
            // Exercise the real Window, ContentControl and selected page without
            // nesting a modal Dispatcher frame or racing a queued Close callback.
            // This changes only the test path, not how normal settings are shown.
            try {
                dialog.Show();
                dialog.UpdateLayout();
                if (!dialog.IsLoaded) throw new InvalidOperationException("Impostazioni non caricate: " + initialSection);
            } finally { dialog.Close(); }
        } else dialog.ShowDialog();
    }
}
