using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PulseLight;

// Native NEXUS maintenance pages integrated in the ONE PulseLight settings window.
// This restores the original device configuration workflow; these controls are
// separate from live musical controls and never invent ONLINE state.
sealed partial class ConsoleWindow {
    static NexusNode SelectedNexus(ComboBox selector)=>selector.SelectedIndex==1?NexusNode.Mobile:NexusNode.Cucina;
    static ComboBox NexusDeviceSelector()=>new(){ItemsSource=new[]{"ESP-CUCINA · 8 canali","ESP-MOBILE · 2 canali"},SelectedIndex=0,MinHeight=36};
    string RequireNexusPairing(){
        string name=nexusOptions.PairingFile;
        if(!ValidNexusPairingFile(name))throw new InvalidDataException("Seleziona prima l'abbinamento.json ORIGINALE in Rete e abbinamento.");
        return name;
    }
    void DeviceError(Exception ex,string title="NEXUS / ESP32")=>MessageBox.Show(this,ex.Message,title,MessageBoxButton.OK,MessageBoxImage.Warning);
    StackPanel BuildNexusWifiPage(){
        var root=Ui.Stack(
            Ui.T("WI-FI / DISPOSITIVI NEXUS",21,"#7FE7CA",true),
            Ui.T("Le reti NEXUS-esp-cucina e NEXUS-esp-mobile sono access point DI CONFIGURAZIONE: " +
                "non vengono trasmesse mentre gli ESP32 sono collegati normalmente al router. " +
                "La connessione LAN degli ESP è separata dalla lista delle reti da configurare.",12,"#AFC4D8"),
            Ui.T("1 · Dispositivo da controllare",14,"#E3E9F7",true));
        var role=NexusDeviceSelector();root.Children.Add(role);
        var lanStatus=Ui.T("Stato della connessione LAN: verifica in corso…",12,"#7FE7CA");
        lanStatus.TextWrapping=TextWrapping.Wrap;root.Children.Add(lanStatus);
        void RefreshLanStatus(){
            string Format(NexusNode n,string label){
                var state=nexusLink?.Status(n);
                if(state==null)return label+": app non collegata all'ESP";
                if(!state.Online)return DescribePeer(label,state);
                return label+": ONLINE sulla rete locale · "+state.Ip+
                    (state.Armed?" · ARMATO":" · DISARMATO")+" · segnale "+state.Rssi+" dBm";
            }
            lanStatus.Text=Format(NexusNode.Cucina,"ESP-CUCINA")+"\n"+
                Format(NexusNode.Mobile,"ESP-MOBILE")+"\n"+
                "Reti già salvate: usa 'Leggi profili ESP' con firmware aggiornato; password mai visibili.";
        }
        var refresh=Ui.Btn("Aggiorna stato ESP collegati alla LAN",RefreshLanStatus,"#38516C");
        refresh.MinHeight=40;root.Children.Add(refresh);
        var refreshTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        refreshTimer.Tick+=(_,_)=>RefreshLanStatus();
        root.Loaded+=(_,_)=>{RefreshLanStatus();refreshTimer.Start();};
        root.Unloaded+=(_,_)=>refreshTimer.Stop();
        root.Children.Add(Ui.T("2 · Reti MEMORIZZATE nelle schede (nessuna password)",14,"#E3E9F7",true));
        var stored=Ui.T("Premi 'Leggi profili ESP' per vedere gli SSID memorizzati. Richiede il nuovo firmware su entrambe le schede.",12,"#AFC4D8");
        stored.TextWrapping=TextWrapping.Wrap;root.Children.Add(stored);
        bool listBusy=false;
        var listButton=Ui.Btn("Leggi profili ESP sulla rete locale",async ()=>{
            if(listBusy)return;
            listBusy=true;
            try {
                var link=nexusLink;
                if(link==null){stored.Text="Collega NEXUS nella pagina Rete e abbinamento.";return;}
                stored.Text="Lettura autenticata delle reti salvate…";
                string[] answers=new string[2];
                foreach(var (index,node,label) in new[]{(0,NexusNode.Cucina,"ESP-CUCINA"),(1,NexusNode.Mobile,"ESP-MOBILE")}){
                    if(!link.Status(node).Online){answers[index]=label+": non collegato alla LAN";continue;}
                    try{
                        NexusSavedNetworks result=await link.ReadSavedNetworksAsync(node);
                        answers[index]=label+" · "+result.Ssids.Count+" profili salvati:\n"+
                            (result.Ssids.Count==0?"  Nessuno":string.Join("\n",
                                result.Ssids.Select((name,i)=>"  " +(i+1)+". "+name+
                                    (i==result.ActiveIndex?"  [CONNESSA]":""))));
                    }catch(Exception ex){answers[index]=label+": "+ex.Message;}
                }
                stored.Text=string.Join("\n\n",answers);
            }finally{listBusy=false;}
        },"#38516C");listButton.MinHeight=42;root.Children.Add(listButton);
        root.Children.Add(Ui.T("3 · Apri l'AP per aggiungere una rete",14,"#E3E9F7",true));
        var setupMessage=Ui.T("Se la scheda è ONLINE, puoi aprire l'AP da qui. " +
            "La scheda verrà disarmata e si riavvierà: la connessione LAN sarà interrotta. " +
            "Non vengono cancellati i profili Wi-Fi salvati.",12,"#E6C28A");
        setupMessage.TextWrapping=TextWrapping.Wrap;root.Children.Add(setupMessage);
        bool busy=false;
        var startSetup=Ui.Btn("Apri configurazione Wi-Fi su ESP collegato",async ()=>{
            if(busy)return;
            var target=SelectedNexus(role);
            var link=nexusLink;
            if(link==null||!link.Status(target).Online){
                setupMessage.Text="La scheda selezionata non risulta ONLINE nell'app. " +
                    "Apri prima NEXUS · Rete e verifica abbinamento e IP; in alternativa usa BOOT sulla scheda.";
                return;
            }
            if(auto||scorePlaying){
                setupMessage.Text="Prima ferma la regia musicale: non si può interrompere un ESP durante lo show.";
                return;
            }
            if(MessageBox.Show(this,"Vuoi aprire la configurazione Wi-Fi di "+
                NexusDeviceService.AccessPointName(target)+"?\n\n"+
                "Le uscite saranno disattivate, l'ESP si riavvierà e sparirà temporaneamente dalla LAN. " +
                "Le reti già salvate e le chiavi di abbinamento resteranno in memoria.",
                "NEXUS / Modalità configurazione",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            busy=true;
            try {
                setupMessage.Text="Disarmo confermato in corso…";
                int result=await link.DisarmAsync(target);
                if(result!=0){setupMessage.Text="Disarmo NON confermato (codice "+result+"). Operazione bloccata.";return;}
                // The firmware ACK may precede the next periodic STATE packet.
                for(int attempt=0;attempt<10&&link.Status(target).Armed;attempt++)
                    await Task.Delay(180);
                if(link.Status(target).Armed){setupMessage.Text="ESP ancora ARMATO: ingresso in AP non consentito.";return;}
                result=await link.RequestSetupAsync(target);
                setupMessage.Text=result==0?
                    "Richiesta confermata: l'ESP si riavvia e attiva "+
                    NexusDeviceService.AccessPointName(target)+". Apri Wi-Fi Windows, collegati alla rete NEXUS, " +
                    "quindi premi Scansiona reti. La rete NEXUS potrebbe richiedere alcuni secondi per apparire.":
                    "Riavvio in configurazione NON confermato (codice "+result+"). Usa BOOT se necessario.";
            }catch(Exception ex){setupMessage.Text="Impossibile entrare in configurazione: "+ex.Message;}
            finally{busy=false;RefreshLanStatus();}
        },"#275C56");startSetup.MinHeight=48;root.Children.Add(startSetup);
        var apText=Ui.T("Rete di configurazione non attiva in modalità LAN normale.",12,"#AFC4D8");
        apText.TextWrapping=TextWrapping.Wrap;root.Children.Add(apText);
        void UpdateAp(){apText.Text="Per configurare "+NexusDeviceService.AccessPointName(SelectedNexus(role))+
            ", collega Windows a QUESTO access point (anche se compare 'Nessun Internet'). " +
            "Se l'ESP non è online nell'app e l'AP è assente, tieni premuto BOOT per circa 5 secondi " +
            "a scheda alimentata. Non cancellare la flash.";}
        role.SelectionChanged+=(_,_)=>UpdateAp();UpdateAp();
        var apBtns=new UniformGrid{Columns=2,Margin=new Thickness(0,7,0,9)};
        var passwordAp=Ui.Btn("Mostra password AP",()=>{
            try {
                var (key,ap,_)=NexusDeviceService.Identity(RequireNexusPairing(),SelectedNexus(role));
                CryptographicOperations.ZeroMemory(key);
                MessageBox.Show(this,ap,"Password AP (solo questa finestra)",MessageBoxButton.OK,MessageBoxImage.Information);
            }catch(Exception ex){DeviceError(ex);}
        },"#38516C");
        var openWindows=Ui.Btn("Apri Wi-Fi Windows",()=>{
            try{Process.Start(new ProcessStartInfo("ms-settings:network-wifi"){UseShellExecute=true});}
            catch(Exception ex){DeviceError(ex);}
        },"#38516C");
        passwordAp.MinHeight=openWindows.MinHeight=40;apBtns.Children.Add(passwordAp);apBtns.Children.Add(openWindows);
        root.Children.Add(apBtns);
        root.Children.Add(Ui.T("4 · Cerca la rete di destinazione (2,4 GHz)",14,"#E3E9F7",true));
        var ssid=Ui.Box("");ssid.MinHeight=35;root.Children.Add(ssid);
        var info=Ui.T("Le reti trovate sono quelle visibili alla scheda, non quelle del PC.",12,"#AFC4D8");
        info.TextWrapping=TextWrapping.Wrap;root.Children.Add(info);
        var found=new ComboBox{MinHeight=35};root.Children.Add(found);
        found.SelectionChanged+=(_,_)=>{if(found.SelectedItem is string name)ssid.Text=name;};
        var scan=Ui.Btn("Scansiona reti dal NEXUS AP",async ()=>{
            if(busy)return;busy=true;
            try{
                info.Text="Lettura delle reti a 2,4 GHz viste DALL'ESP in modalità AP… " +
                    "Questo elenco non rappresenta le reti salvate.";
                string[] networks=await NexusDeviceService.ScanAsync(SelectedNexus(role));
                found.ItemsSource=networks;
                info.Text=networks.Length==0?"Nessuna rete rilevata dall'ESP. Verifica che Windows sia collegato al suo AP; " +
                    "altrimenti inserisci manualmente l'SSID della rete a 2,4 GHz.":
                    $"{networks.Length} reti trovate. Seleziona quella desiderata oppure scrivi l'SSID.";
             }catch(Exception ex){info.Text="Impossibile leggere l'AP selezionato. " +
                "Collega Windows alla rete NEXUS-esp-* e riprova: "+ex.Message;}
            finally{busy=false;}
        },"#38516C");scan.MinHeight=39;root.Children.Add(scan);
        root.Children.Add(Ui.T("5 · Password della nuova rete",14,"#E3E9F7",true));
        var pass=new PasswordBox{MinHeight=35,Margin=new Thickness(0,4,0,12)};
        root.Children.Add(pass);
        var save=Ui.Btn("Salva rete nella scheda e collega",async ()=>{
            if(busy)return;
            if(MessageBox.Show(this,"Hai collegato il PC all'access point della scheda selezionata?\n"+
                "Questa operazione aggiunge o aggiorna una rete salvata nell'ESP32. Non cambia l'abbinamento.",
                "Configurazione Wi-Fi",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            busy=true;
            try{
                info.Text="Invio delle credenziali protetto da AES-GCM…";
                string result=await NexusDeviceService.ProvisionAsync(RequireNexusPairing(),SelectedNexus(role),ssid.Text,pass.Password);
                pass.Clear();info.Text=result;
            }catch(Exception ex){pass.Clear();info.Text="Configurazione non riuscita: "+ex.Message;}
            finally{busy=false;}
        },"#275C56");save.MinHeight=44;root.Children.Add(save);
        var notes=Ui.T("Dopo la conferma, il PC deve tornare sulla normale rete Wi-Fi. " +
            "Il firmware ricorda al massimo 10 SSID (l'ultima rete configurata ha priorità). " +
            "Con firmware aggiornato puoi leggere gli SSID già salvati dalla LAN; le password rimangono private e la cancellazione individuale non è disponibile.",12,"#E6C28A");
        notes.TextWrapping=TextWrapping.Wrap;root.Children.Add(notes);
        return root;
    }
    StackPanel BuildNexusHardwarePage(){
        var root=Ui.Stack(Ui.T("PARAMETRI FISICI ESP32",21,"#7FE7CA",true),
            Ui.T("Leggi i valori confermati dal dispositivo prima di scrivere. Tutte le uscite devono essere disarmate.",12,"#E6C28A"));
        var role=NexusDeviceSelector();root.Children.Add(role);
        var state=Ui.T("Parametri in attesa della scheda",12,"#AFC4D8");state.TextWrapping=TextWrapping.Wrap;root.Children.Add(state);
        var connection=Ui.T("",12,"#7FE7CA");root.Children.Add(connection);
        NexusLink? loadedLink=null;
        NexusNode? loadedRole=null;
        var low=new CheckBox{Content="Relè active-low · inverti polarità ingressi",Foreground=Ui.B("#E3E9F7")};
        var mobile=new CheckBox{Content="Gruppo 4 luci su ESP-MOBILE CH1",Foreground=Ui.B("#E3E9F7")};
        root.Children.Add(low);root.Children.Add(mobile);
        root.Children.Add(Ui.T("Ingresso microfono",13));
        var mic=new ComboBox{ItemsSource=new[]{"Nessuno","I²S / INMP441","Analogico / MAX9814"},SelectedIndex=0,MinHeight=36};root.Children.Add(mic);
        root.Children.Add(Ui.T("Intervallo minimo relè (ms, 100–10000)",12));var gap=Ui.Box("1000");root.Children.Add(gap);
        root.Children.Add(Ui.T("Failsafe perdita comando (ms, 800–5000)",12));var lease=Ui.Box("1500");root.Children.Add(lease);
        root.Children.Add(Ui.T("Fumo CH7: limite erogazione (ms, 200–5000)",12));var fogmax=Ui.Box("2000");root.Children.Add(fogmax);
        root.Children.Add(Ui.T("Fumo CH7: pausa minima (ms, 5000–180000)",12));var pause=Ui.Box("30000");root.Children.Add(pause);
        var noise=Ui.T("Calibrazione: seleziona un ESP con microfono abilitato.",12,"#AFC4D8");
        root.Children.Add(noise);
        void Read(){
            var s=nexusLink?.Status(SelectedNexus(role));
            if(s==null||!s.Online){loadedRole=null;state.Text="Parametri in attesa della scheda.";return;}
            loadedLink=nexusLink;loadedRole=SelectedNexus(role);
            state.Text="Parametri letti dalla scheda.";
            low.IsChecked=(s.Flags&2)!=0;mobile.IsChecked=(s.Flags&4)!=0;
            mobile.IsEnabled=SelectedNexus(role)==NexusNode.Mobile;
            mic.SelectedIndex=Math.Clamp((int)s.Mic,0,2);gap.Text=s.Gap.ToString();lease.Text=s.Lease.ToString();
            fogmax.Text=s.FogMax.ToString();pause.Text=s.FogPause.ToString();
            noise.Text=$"Rumore di fondo: {s.Noise} / 32768 · Overrun: {s.MicOverruns}"+
                ((s.Flags&32)!=0?" · CALIBRAZIONE ATTIVA":"");
        }
        void RefreshConnection(){
            var r=SelectedNexus(role);var current=nexusLink?.Status(r);
            connection.Text=DescribePeer(r==NexusNode.Cucina?"ESP-CUCINA":"ESP-MOBILE",current);
            if(current?.Online!=true){loadedRole=null;return;}
            if(loadedLink!=nexusLink||loadedRole!=r)Read();
        }
        var stateTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        stateTimer.Tick+=(_,_)=>RefreshConnection();
        root.Loaded+=(_,_)=>{RefreshConnection();stateTimer.Start();};
        root.Unloaded+=(_,_)=>stateTimer.Stop();
        role.SelectionChanged+=(_,_)=>{loadedRole=null;RefreshConnection();};
        root.Children.Add(Ui.Btn("Leggi stato confermato dall'ESP",Read,"#38516C"));
        bool busy=false;
        root.Children.Add(Ui.Btn("Scrivi parametri sulla scheda",async ()=>{
            if(busy)return;
            if(nexusLink==null){state.Text="Collega prima i due dispositivi.";return;}
            var r=SelectedNexus(role);var old=nexusLink.Status(r);
            if(loadedRole!=r||loadedLink!=nexusLink){RefreshConnection();state.Text="Rileggi i valori di questa scheda prima di applicare le modifiche.";return;}
            if(!old.Online||old.Armed){state.Text="Per scrivere i parametri l'ESP deve essere online e disarmato.";return;}
            if(!int.TryParse(gap.Text,out int g)||!int.TryParse(lease.Text,out int l)||
               !int.TryParse(fogmax.Text,out int f)||!int.TryParse(pause.Text,out int p)){
                state.Text="Inserisci soltanto numeri interi nei quattro campi.";return;
            }
            byte flags=(byte)((low.IsChecked==true?1:0)|(r==NexusNode.Mobile&&mobile.IsChecked==true?2:0));
            bool changePolarity=((old.Flags&2)!=0)!=(low.IsChecked==true);
            if(changePolarity&&MessageBox.Show(this,
                "ATTENZIONE: cambio di polarità active-low. Scollega i carichi dai relè prima di procedere. Confermi?",
                "Sicurezza relè",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            if(r==NexusNode.Cucina&&(f>old.FogMax||p<old.FogPause)&&
               MessageBox.Show(this,"I nuovi limiti del fumo sono meno restrittivi. Hai verificato il manuale del produttore?",
               "Sicurezza fumo",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            busy=true;
            try {
                int result=await nexusLink.ApplyHardwareLimitsAsync(r,flags,(byte)mic.SelectedIndex,g,f,p,l);
                state.Text=result==0?"Configurazione confermata dall'ESP. Aggiorna lo stato per vedere i nuovi valori.":
                    "Configurazione rifiutata/non confermata · codice " + result;
            }catch(Exception ex){state.Text="Scrittura non riuscita: "+ex.Message;}
            finally{busy=false;}
        },"#275C56"));
        root.Children.Add(Ui.Btn("Calibra microfono (ESP disarmato)",async ()=>{
            if(nexusLink==null){noise.Text="ESP non collegato.";return;}
            if(busy)return;busy=true;
            try{
                int result=await nexusLink.RequestCalibrationAsync(SelectedNexus(role));
                noise.Text=result==0?"Calibrazione avviata. Rileggi lo stato fra qualche secondo.":
                    "Calibrazione non consentita/confermata · codice "+result;
            }catch(Exception ex){noise.Text=ex.Message;}finally{busy=false;}
        },"#38516C"));
        root.Children.Add(Ui.T("CH7 rimane riservato al comando remoto del fumo. CH8 è indipendente dalla regia. " +
            "Non modificare la polarità con carichi collegati.",12,"#E6C28A"));
        return root;
    }
    StackPanel BuildNexusMaintenancePage(){
        var root=Ui.Stack(Ui.T("MANUTENZIONE NEXUS",21,"#7FE7CA",true),
            Ui.T("Ripristinate le operazioni del NEXUS originale: modalità Wi-Fi e OTA autenticato, su richiesta esplicita.",12,"#AFC4D8"));
        var role=NexusDeviceSelector();root.Children.Add(role);
        var feedback=Ui.T("Le operazioni richiedono un ESP online e DISARMATO. Se offline usa il pulsante BOOT fisico.",12,"#E6C28A");
        feedback.TextWrapping=TextWrapping.Wrap;root.Children.Add(feedback);
        bool busy=false;
        async Task<bool> SafeDisarmAsync(NexusNode r){
            if(nexusLink==null){feedback.Text="Collega prima le schede in Rete e abbinamento.";return false;}
            if(auto||scorePlaying){feedback.Text="Ferma la regia musicale prima della manutenzione ESP.";return false;}
            int code=await nexusLink.DisarmAsync(r);
            if(code!=0){feedback.Text="Disarmo non confermato · codice "+code;return false;}
            await Task.Delay(300);
            if(nexusLink.Status(r).Armed){feedback.Text="Stato ESP ancora ARMATO: manutenzione bloccata.";return false;}
            return true;
        }
        var ap=Ui.Btn("Riavvia scheda in modalità configurazione Wi-Fi",async ()=>{
            if(busy)return;
            var r=SelectedNexus(role);
            if(MessageBox.Show(this,"Confermi il riavvio di "+NexusDeviceService.AccessPointName(r)+
                " in modalità configurazione? Le reti salvate non vengono cancellate.","ESP / Wi-Fi",
                MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            busy=true;
            try{
                if(!await SafeDisarmAsync(r))return;
                int code=await nexusLink!.RequestSetupAsync(r);
                feedback.Text=code==0?"Richiesta confermata. Collega il PC all'AP e apri Configura Wi-Fi.":
                    "Modalità configurazione non confermata · codice "+code;
            }catch(Exception ex){feedback.Text=ex.Message;}
            finally{busy=false;}
        },"#38516C");ap.MinHeight=44;root.Children.Add(ap);
        root.Children.Add(Ui.T("Aggiornamento firmware OTA",15,"#E3E9F7",true));
        root.Children.Add(Ui.T("Solo file .bin compilato con le CHIAVI ORIGINALI e per la scheda selezionata. " +
            "L'OTA è disponibile soltanto se il firmware attuale lo supporta.",12,"#AFC4D8"));
        var image=Ui.Box("");image.IsReadOnly=true;root.Children.Add(image);
        root.Children.Add(Ui.Btn("Seleziona firmware .bin",()=>{
            var dialog=new OpenFileDialog{Title="Firmware NEXUS per la scheda selezionata",Filter="Firmware ESP32|*.bin"};
            if(dialog.ShowDialog(this)==true)image.Text=dialog.FileName;
        },"#38516C"));
        var update=Ui.Btn("Disarma e aggiorna firmware via OTA",async ()=>{
            if(busy)return;
            var r=SelectedNexus(role);
            if(!File.Exists(image.Text)){feedback.Text="Scegli prima un file firmware .bin.";return;}
            if(MessageBox.Show(this,"ATTENZIONE: OTA modifica il firmware di "+NexusDeviceService.AccessPointName(r)+
                ". Verifica di aver selezionato il .bin corretto e scollegato i carichi. Procedere?",
                "Aggiornamento ESP32",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            busy=true;
            try{
                if(!await SafeDisarmAsync(r))return;
                int code=await nexusLink!.RequestOtaWindowAsync(r);
                if(code!=0){feedback.Text="Finestra OTA non confermata · codice "+code;return;}
                string ip=nexusLink.Status(r).Ip;
                feedback.Text="Trasferimento firmware in corso…";
                string path=RequireNexusPairing(),file=image.Text;
                string result=await Task.Run(()=>NexusDeviceService.UploadOtaAsync(path,r,ip,file).GetAwaiter().GetResult());
                feedback.Text=result;
            }catch(Exception ex){feedback.Text="OTA interrotto: "+ex.Message;}
            finally{busy=false;}
        },"#922C4B");update.MinHeight=44;root.Children.Add(update);
        root.Children.Add(Ui.T("Se la scheda non si collega più, usa il caricamento USB PlatformIO e il firmware compatibile, " +
            "senza cancellare la flash e senza cambiare l'abbinamento.",12,"#E6C28A"));
        return root;
    }
}
