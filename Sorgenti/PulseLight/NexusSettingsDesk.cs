using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly TextBlock armCucina=Ui.T("Non collegato",12,"#D0DDF1");
    readonly TextBlock armMobile=Ui.T("Non collegato",12,"#D0DDF1");
    readonly TextBlock armMode=Ui.T("In attesa di collegamento",13,"#F8BB6B",true);
    readonly TextBlock armFeedback=Ui.T("L'armo richiede la conferma dell'operatore.",12,"#C5D6EB");
    static string ArmResult(int code)=>code switch{
        0=>"confermato",-2=>"offline",-3=>"operazione in corso",-5=>"nessuna conferma",_=>"rifiutato ("+code+")"};
    async Task ArmBoards(params NexusNode[] nodes){
        var link=nexusLink;
        if(link==null||blackout){armFeedback.Text="Collega le schede e ripristina il blackout generale.";return;}
        string names=string.Join(" + ",nodes).ToUpperInvariant();
        if(MessageBox.Show(systemSettingsWindow??(Window)this,
            $"Confermi l'armo di {names}? Verifica area, collegamenti e uscite, incluso CH7 su CUCINA.",
            "Armo ESP",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        if(blackout||link!=nexusLink){armFeedback.Text="Stato cambiato. Controlla la connessione.";return;}
        armFeedback.Text="Richiesta di armo in corso…";
        var results=await Task.WhenAll(nodes.Select(n=>link.ArmExplicitly(n)));
        if(link==nexusLink)armFeedback.Text=string.Join("    ·    ",nodes.Select((n,i)=>n+" "+ArmResult(results[i])));
    }
    async Task DisarmBoard(NexusNode node){
        var link=nexusLink;if(link==null){armFeedback.Text="Scheda non collegata.";return;}
        nexusFixed=false;
        if(node==NexusNode.Cucina){
            nexusManualKitchen=0;nexusExtraCucina=false;
            if(nexusExtraACheck!=null)nexusExtraACheck.IsChecked=false;
        }else{
            nexusManualMobile=0;nexusExtraMobile=false;
            if(nexusExtraBCheck!=null)nexusExtraBCheck.IsChecked=false;
        }
        armFeedback.Text="Richiesta disarmo "+node+"…";
        int code=await link.DisarmAsync(node);
        if(link==nexusLink)armFeedback.Text=node+" · disarmo "+ArmResult(code);
    }
    // Read only a small local JSON file; never log, export or show its keys.
    static bool ValidNexusPairingFile(string path){
        try {
            var info=new FileInfo(path);
            if(!info.Exists||info.Length<=0||info.Length>64*1024)return false;
            using var json=JsonDocument.Parse(File.ReadAllText(path));
            foreach(string role in new[]{"relay","audio"}){
                var dev=json.RootElement.GetProperty(role);
                string key=dev.GetProperty("key").GetString()??"";
                string ap=dev.GetProperty("ap").GetString()??"";
                string ota=dev.GetProperty("ota").GetString()??"";
                if(key.Length!=64||ap.Length<8||ota.Length<12)return false;
                foreach(char ch in key)if(!Uri.IsHexDigit(ch))return false;
            }
            return true;
        }catch{return false;}
    }
    static string? FindExistingNexusPairing(){
        var known=new[]{
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"NexusLight"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NexusLight"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")
        };
        var folders=new Stack<(string Folder,int Depth)>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var folder in known)if(!string.IsNullOrWhiteSpace(folder)&&Directory.Exists(folder))
            folders.Push((folder,0));
        int checkedFolders=0;
        while(folders.Count>0&&checkedFolders<4500){
            var (folder,depth)=folders.Pop();
            if(!seen.Add(folder))continue;
            checkedFolders++;
            string candidate=System.IO.Path.Combine(folder,"abbinamento.json");
            if(ValidNexusPairingFile(candidate))return candidate;
            if(depth>=6)continue;
            try {
                foreach(string sub in Directory.EnumerateDirectories(folder)){
                    string name=System.IO.Path.GetFileName(sub);
                    if(name.StartsWith('.')||name.Equals("node_modules",StringComparison.OrdinalIgnoreCase)||
                        name.Equals(".venv",StringComparison.OrdinalIgnoreCase)||
                        name.Equals("AppData",StringComparison.OrdinalIgnoreCase)||
                        name.Equals("obj",StringComparison.OrdinalIgnoreCase)||
                        name.Equals("bin",StringComparison.OrdinalIgnoreCase))continue;
                    try {if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)continue;}
                    catch{continue;}
                    folders.Push((sub,depth+1));
                }
            }catch(UnauthorizedAccessException){}catch(IOException){}
        }
        return null;
    }
    UIElement BuildNexusSettingsPage(){
        var main=new TabControl{Background=Ui.B("#101929"),Foreground=Ui.B("#F1F4FC"),BorderThickness=new(0)};
        void Page(string name,StackPanel content){
            var view=new ScrollViewer{Content=Ui.Card(content,"#142136"),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            main.Items.Add(new TabItem{Header=name,Content=view,Foreground=Ui.B("#101929"),Padding=new(12,9,12,9)});
        }
        var net=Ui.Stack(
            Ui.T("RETE E ABBINAMENTO",20,"#7FE7CA",true),
            Ui.T("Solo rete locale · Chiavi private mai incluse nel pacchetto o negli show.",12,"#AFC4D8"));
        var keys=Ui.Box(nexusOptions.PairingFile);keys.IsReadOnly=true;
        net.Children.Add(Ui.T("File di abbinamento originale",14,"#E3E9F7",true));
        net.Children.Add(Ui.T("È un file JSON creato durante la configurazione delle due schede. " +
            "Contiene le loro chiavi: non è presente nello ZIP e non va condiviso.",12,"#AFC4D8"));
        net.Children.Add(keys);
        var pairFeedback=Ui.T("Percorso non selezionato. Prova Cerca sul PC oppure Scegli file.",11,"#E6C28A");
        if(!string.IsNullOrWhiteSpace(nexusOptions.PairingFile))
            pairFeedback.Text=ValidNexusPairingFile(nexusOptions.PairingFile)
                ? "File originale trovato: puoi impostare gli IP e collegare le schede."
                : "Il percorso salvato non contiene più un abbinamento valido. Cercane una copia.";
        net.Children.Add(pairFeedback);
        var pairActions=new UniformGrid{Columns=2,Margin=new Thickness(0,4,0,8)};
        var choosePair=Ui.Btn("Scegli file JSON",()=>{
            var open=new OpenFileDialog{Filter="Abbinamento NEXUS|abbinamento.json|File JSON|*.json",
                Title="Seleziona l'abbinamento ORIGINALE delle due schede"};
            if(open.ShowDialog(this)!=true)return;
            if(!ValidNexusPairingFile(open.FileName)){
                MessageBox.Show(this,"Il file non contiene un abbinamento NEXUS valido per ESP-CUCINA e ESP-MOBILE. " +
                    "Non generare chiavi nuove per schede già configurate.","Abbinamento",MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            nexusOptions.PairingFile=open.FileName;keys.Text=open.FileName;nexusOptions.Save();
            pairFeedback.Text="File originale selezionato. Controlla gli indirizzi IP prima di collegare.";
        },"#38516C");
        choosePair.MinHeight=42;choosePair.FontSize=12;choosePair.Padding=new Thickness(6,7,6,7);
        var findPair=Ui.Btn("Cerca sul PC",async ()=>{
            pairFeedback.Text="Ricerca in corso nelle cartelle NEXUS, Desktop, Documenti e Download…";
            try {
                string? found=await Task.Run(FindExistingNexusPairing);
                if(found==null){
                    pairFeedback.Text="Nessuna copia valida trovata nelle cartelle comuni. Usa Scegli file JSON se è su un altro disco.";
                    return;
                }
                nexusOptions.PairingFile=found;keys.Text=found;nexusOptions.Save();
                pairFeedback.Text="Abbinamento originale trovato. Verifica gli IP, poi premi Salva indirizzi e connetti.";
            } catch(Exception ex){pairFeedback.Text="Ricerca non riuscita: "+ex.Message;}
        },"#38516C");
        findPair.MinHeight=42;findPair.FontSize=12;findPair.Padding=new Thickness(6,7,6,7);
        pairActions.Children.Add(choosePair);pairActions.Children.Add(findPair);
        net.Children.Add(pairActions);
        net.Children.Add(Ui.T("Percorsi comuni: %APPDATA%\\NexusLight\\abbinamento.json oppure " +
            "NEXUS-FIRMWARE\\privato\\abbinamento.json. Non creare un nuovo file se gli ESP sono già abbinati.",
            11,"#9CB6D4"));
        var cucinaIp=Ui.Box(nexusOptions.CucinaIp);
        var mobileIp=Ui.Box(nexusOptions.MobileIp);
        net.Children.Add(Ui.T("ESP-CUCINA · indirizzo IPv4 locale",12));net.Children.Add(cucinaIp);
        net.Children.Add(Ui.T("ESP-MOBILE · indirizzo IPv4 locale",12));net.Children.Add(mobileIp);
        net.Children.Add(Ui.Btn("Rileva ESP con mDNS nella rete locale",async ()=>{
            pairFeedback.Text="Ricerca esp-cucina.local e esp-mobile.local…";
            async Task<string?> Resolve(string name){
                try{
                    var found=await System.Net.Dns.GetHostAddressesAsync(name,System.Net.Sockets.AddressFamily.InterNetwork);
                    return found.FirstOrDefault()?.ToString();
                }catch(System.Net.Sockets.SocketException){return null;}
            }
            var ips=await Task.WhenAll(Resolve("esp-cucina.local"),Resolve("esp-mobile.local"));
            if(ips[0]!=null)cucinaIp.Text=ips[0];
            if(ips[1]!=null)mobileIp.Text=ips[1];
            pairFeedback.Text=$"CUCINA {ips[0]??"non rilevato"} · MOBILE {ips[1]??"non rilevato"}. " +
                "Controlla gli indirizzi e premi Salva indirizzi e connetti.";
        },"#38516C"));
        net.Children.Add(Ui.Btn("Salva indirizzi e connetti",()=>{
            ConnectNexus(cucinaIp.Text.Trim(),mobileIp.Text.Trim());
        },"#275C56"));
        net.Children.Add(Ui.T("La verifica dello stato ONLINE viene dall'ESP. La richiesta non equivale a una connessione confermata.",11,"#E6C28A"));
        Page("Rete / abbinamento",net);
        Page("Configura Wi-Fi",BuildNexusWifiPage());
        Page("Parametri schede",BuildNexusHardwarePage());
        Page("Firmware / OTA",BuildNexusMaintenancePage());

        var control=Ui.Stack(Ui.T("REGIA / CANALI A RELE'",20,"#7FE7CA",true),
            Ui.T("CH1–6 = sei luci cucina; mobile CH1 = quattro lampade sullo stesso relè. CH7 = fumo; CH8 = uscita indipendente.",12,"#AFC4D8"));
        var include=new CheckBox{Content="Includi NEXUS nella regia musicale PulseLight",IsChecked=nexusOptions.Enabled,
            Foreground=Ui.B("#E3E9F7"),Margin=new(0,8,0,8)};
        include.Checked+=(_,_)=>{nexusOptions.Enabled=true;nexusOptions.Save();};
        include.Unchecked+=(_,_)=>{nexusFixed=false;nexusOptions.Enabled=false;nexusOptions.Save();ReleaseNexusKeys();nexusLink?.StopLiveEffects();};control.Children.Add(include);
        control.Children.Add(Ui.T("TEMPI EFFETTI ESP · configurazione separata",15,"#E3E9F7",true));
        control.Children.Add(Ui.T("La regia utilizza lo STESSO clock Pulse Music e i dati analizzati da FFmpeg, senza aprire un secondo player. " +
            "Ogni scheda ha la propria velocità, rispettando SEMPRE il minimo fisico confermato dall'ESP.",11,"#AFC4D8"));
        var kitchenSpeed=Ui.Box(ConfiguredNexusSpeed(NexusNode.Cucina).ToString());
        var mobileSpeed=Ui.Box(ConfiguredNexusSpeed(NexusNode.Mobile).ToString());
        control.Children.Add(Ui.T("ESP-CUCINA · intervallo desiderato (100–2000 ms)",12));
        control.Children.Add(kitchenSpeed);
        control.Children.Add(Ui.T("ESP-MOBILE · intervallo desiderato (100–2000 ms)",12));
        control.Children.Add(mobileSpeed);
        var speedReadout=Ui.T("",12,"#E6C28A");
        speedReadout.TextWrapping=TextWrapping.Wrap;
        void ReadSpeeds(){
            string Speed(NexusNode role){
                int request=ConfiguredNexusSpeed(role);
                var state=nexusLink?.Status(role);
                return state?.Online==true?$"{Math.Max(request,NexusLink.EffectiveGap(state))} ms · richiesto {request}, limite canale veloce {NexusLink.EffectiveGap(state)} (SET ESP {state.Gap})":
                    $"{request} ms richiesti · {state?.Label??"non collegato"}";
            }
            speedReadout.Text="CUCINA "+Speed(NexusNode.Cucina)+"  /  MOBILE "+Speed(NexusNode.Mobile);
        }
        void ApplySpeeds(int ka,int mb){
            nexusOptions.KitchenStepMs=ka;nexusOptions.MobileStepMs=mb;
            nexusOptions.Save();nexusPlans.Clear();scoreStrip.InvalidateVisual();
            nexusLink?.UpdateLiveEffectSpeed(NexusNode.Cucina,ka);
            nexusLink?.UpdateLiveEffectSpeed(NexusNode.Mobile,mb);
            ReadSpeeds();
        }
        void Preset(int ms){
            kitchenSpeed.Text=mobileSpeed.Text=ms.ToString();
            ApplySpeeds(ms,ms);
        }
        control.Children.Add(Ui.T("PROFILO RELÈ (come NEXUS) · canale veloce KEYS: riaccensione dopo 100 ms",12,"#E3E9F7",true));
        var relayProfile=new ComboBox{ItemsSource=new[]{"Prudente","Bilanciato","Veloce"},SelectedItem=nexusOptions.RelayProfile};
        relayProfile.SelectionChanged+=(_,_)=>{if(relayProfile.SelectedItem is string profile){nexusOptions.RelayProfile=profile;nexusOptions.KitchenStepMs=nexusOptions.MobileStepMs=0;
            kitchenSpeed.Text=ConfiguredNexusSpeed(NexusNode.Cucina).ToString();mobileSpeed.Text=ConfiguredNexusSpeed(NexusNode.Mobile).ToString();
            nexusOptions.Save();nexusPlans.Clear();scoreStrip.InvalidateVisual();ReadSpeeds();}};
        control.Children.Add(relayProfile);
        control.Children.Add(Ui.T("Prudente 450 ms · Bilanciato 150 ms · Veloce 110 ms (mobile ×1,25). Verifica sempre la portata di relè e lampade.",11,"#AFC4D8"));
        var presets=new UniformGrid{Columns=3};
        presets.Children.Add(Ui.Btn("Normale · 340 ms",()=>Preset(340)));
        presets.Children.Add(Ui.Btn("Rapido · 200 ms",()=>Preset(200)));
        presets.Children.Add(Ui.Btn("Ultra · 100 ms",()=>Preset(100)));
        control.Children.Add(presets);
        control.Children.Add(Ui.T("Il preset si applica subito. Ogni scheda rispetta il proprio limite fisico. " +
            "Le velocità specifiche del brano hanno la precedenza in AUTO.",11,"#AFC4D8"));
        control.Children.Add(Ui.Btn("Salva velocità scena / effetto live",()=>{
            if(!int.TryParse(kitchenSpeed.Text,out int ka)||ka<100||ka>2000||
               !int.TryParse(mobileSpeed.Text,out int mb)||mb<100||mb>2000){
                MessageBox.Show(this,"Inserisci velocità intere da 100 a 2000 ms per entrambe le schede.",
                    "Velocità NEXUS",MessageBoxButton.OK,MessageBoxImage.Warning);return;
            }
            ApplySpeeds(ka,mb);
        },"#275C56"));
        control.Children.Add(speedReadout);
        control.Loaded+=(_,_)=>ReadSpeeds();
        control.Children.Add(Ui.Btn("Leggi velocità reali degli ESP",ReadSpeeds,"#38516C"));
        control.Children.Add(Ui.Btn("Applica le due velocità hardware (solo DISARMATI)",async ()=>{
            var link=nexusLink;
            if(link==null){speedReadout.Text="Connetti prima le schede.";return;}
            var a=link.Status(NexusNode.Cucina);var b=link.Status(NexusNode.Mobile);
            if(!a.Online||!b.Online||a.Armed||b.Armed){
                speedReadout.Text="Per configurare la velocità entrambe le schede devono essere online e disarmate.";return;
            }
            int ka=ConfiguredNexusSpeed(NexusNode.Cucina),mb=ConfiguredNexusSpeed(NexusNode.Mobile);
            if(kitchenSpeed.Text.Trim()!=ka.ToString()||mobileSpeed.Text.Trim()!=mb.ToString()){
                speedReadout.Text="Salva prima le velocità software desiderate, poi applica quelle hardware.";return;
            }
            if(ka<340||mb<340){
                if(MessageBox.Show(this,$"ATTENZIONE: {ka} ms cucina e {mb} ms mobile. " +
                    "I relè meccanici e molte lampade non sono progettati per commutazioni ripetute così rapide. " +
                    "Usa tempi inferiori a 340 ms soltanto dopo aver verificato le specifiche e la corrente reale dei tuoi moduli/contatti. " +
                    "L'usura, l'arco elettrico e i guasti possono aumentare. Confermi l'idoneità dell'hardware?",
                    "Limiti fisici relè",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            }else if(MessageBox.Show(this,$"Applicare CUCINA {ka} ms e MOBILE {mb} ms? " +
                    "Verifica prima la compatibilità con relè e carichi.",
                    "Velocità hardware ESP",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            try{
                var result=await Task.WhenAll(
                    link.ApplyHardwareLimitsAsync(NexusNode.Cucina,(byte)((a.Flags>>1)&3),a.Mic,ka,a.FogMax,a.FogPause,a.Lease),
                    link.ApplyHardwareLimitsAsync(NexusNode.Mobile,(byte)((b.Flags>>1)&3),b.Mic,mb,b.FogMax,b.FogPause,b.Lease));
                if(nexusLink!=link)return;
                nexusPlans.Clear();
                speedReadout.Text=$"CUCINA: {NexusFogResult(result[0])} · MOBILE: {NexusFogResult(result[1])}. " +
                    "Rileggi gli intervalli effettivamente confermati prima di armare.";
            }catch(Exception ex){speedReadout.Text="Errore impostazione relè: "+ex.Message;}
        },"#275C56"));
        control.Children.Add(Ui.T("100 ms significa al massimo 10 richieste di cambio al secondo, non 10 accensioni complete/s. " +
            "Le commutazioni sono limitate dal firmware e dall'usura dei contatti; lo strobo DMX resta separato.",11,"#E6C28A"));

        Page("Luci / regia",control);
        var fxRoot=Ui.Stack(Ui.T("EFFETTI ESP / PERFORMANCE",20,"#7FE7CA",true),
            Ui.T("Qui si comandano solo le sei luci cucina e il gruppo mobile. Per rete, relè, microfono e limiti hardware usa Impostazioni.",12,"#AFC4D8"));
        fxRoot.Children.Add(Ui.T("EFFETTI ESP LIVE · senza timer grafico",15,"#7FE7CA",true));
        fxRoot.Children.Add(Ui.T("Funzionano in manuale, con ESP armato, anche senza una canzone. " +
            "ESP-MOBILE ha un solo canale per quattro lampade: può pulsare tutto il gruppo, non far correre le luci singolarmente.",11,"#AFC4D8"));
        // Every supported motif remains reachable from the live console.
        // Categories are just presentation filters; the backend still owns a
        // single effects engine and the existing per-device safety limits.
        var strobePatterns=new[]{NexusPattern.StroboRele,NexusPattern.StroboAlternato,
            NexusPattern.StroboCoppie,NexusPattern.FlashDrop,NexusPattern.Raffica,
            NexusPattern.ScintillaRapida,NexusPattern.BattitoDoppio};
        var legacyPatterns=Enum.GetValues<NexusPattern>()
            .Where(x=>x.ToString().StartsWith("Nexus",StringComparison.Ordinal)).ToArray();
        var allPatterns=Enum.GetValues<NexusPattern>()
            .Where(x=>x is not NexusPattern.Automatic and not NexusPattern.SavedScene).ToArray();
        // Classic NEXUS effect bank: large quick-launch tiles instead of an
        // enormous selection list hidden behind a ComboBox.
        var effect=new ComboBox{ItemsSource=allPatterns,SelectedItem=NexusPattern.StroboAlternato};
        var effectSelected=Ui.T("SELEZIONATO  /  StroboAlternato",14,"#7FE7CA",true);
        fxRoot.Children.Add(effectSelected);
        void AddTiles(string title,IEnumerable<NexusPattern> items,bool expanded){
            var tiles=new UniformGrid{Columns=3};
            foreach(var value in items){
                var pattern=value;
                string readable=pattern.ToString().Replace("Nexus","");
                var button=Ui.Btn(readable,()=>{
                    effect.SelectedItem=pattern;
                    effectSelected.Text="SELEZIONATO  /  "+readable;
                },NexusLiveEffects.IsFast(pattern)?"#5B426C":"#2C4962");
                button.MinHeight=62;button.Margin=new Thickness(3);
                button.ToolTip="Seleziona "+readable+" e premi ▶ Effetto CUCINA / MOBILE";
                tiles.Children.Add(button);
            }
            fxRoot.Children.Add(new Expander{Header=title,Content=tiles,
                IsExpanded=expanded,Foreground=Ui.B("#DCE5F8"),Margin=new Thickness(0,5,0,9)});
        }
        AddTiles("01  /  STROBO, RAFFICHE E DROP",strobePatterns,true);
        AddTiles("02  /  NEXUS ORIGINALE",legacyPatterns,true);
        AddTiles("03  /  COREOGRAFIE E INSEGUIMENTI",
            allPatterns.Except(strobePatterns).Except(legacyPatterns),false);
        var target=new ComboBox{ItemsSource=new[]{
            "CUCINA · tutte CH1–6","CUCINA · solo CH1","CUCINA · solo CH2",
            "CUCINA · solo CH3","CUCINA · solo CH4","CUCINA · solo CH5",
            "CUCINA · solo CH6","CUCINA · cassone 1","CUCINA · cassone 2",
            "CUCINA · cassone 3","MOBILE · gruppo CH1"
        },SelectedIndex=0,MinHeight=35};
        fxRoot.Children.Add(Ui.T("DESTINAZIONE EFFETTO · singola luce / cassone / gruppo",13,"#E3E9F7",true));
        fxRoot.Children.Add(target);
        var effectState=Ui.T("Scegli un effetto e avvialo su ciascuna scheda.",12,"#AFC4D8");
        effectState.TextWrapping=TextWrapping.Wrap;fxRoot.Children.Add(effectState);
        var liveSpeed=Ui.Box(ConfiguredNexusSpeed(NexusNode.Cucina).ToString());
        void StartEffect(NexusNode r){
            if(blackout||!nexusOptions.Enabled){effectState.Text="Ripristina BLACKOUT e abilita NEXUS prima del test live.";return;}
            var link=nexusLink;
            if(link==null||effect.SelectedItem is not NexusPattern fx){effectState.Text="Connetti prima NEXUS e scegli un effetto.";return;}
            if(!int.TryParse(liveSpeed.Text,out int configured)||configured<100||configured>2000){effectState.Text="Intervallo effetto non valido (100–2000 ms).";return;}
            int gap=NexusLink.EffectiveGap(link.Status(r));
            byte allowed=r==NexusNode.Mobile?(byte)1:(byte)(target.SelectedIndex switch{
                1=>1,2=>2,3=>4,4=>8,5=>16,6=>32,7=>3,8=>12,9=>48,_=>63});
            if(r==NexusNode.Cucina&&target.SelectedIndex==10){effectState.Text="Per il gruppo MOBILE premi Effetto MOBILE.";return;}
            nexusFixed=false;
            if(link.StartLiveEffect(r,fx,configured,allowed))
                effectState.Text=$"{r}: {fx} attivo · richiesta {configured} ms, effettivi almeno {Math.Max(configured,gap)} ms. " +
                    "STOP arresta soltanto l'effetto, senza disarmare.";
            else effectState.Text=$"{r}: non avviato. L'ESP deve essere ONLINE e ARMATO.";
        }
        var liveButtons=new UniformGrid{Columns=2};
        liveButtons.Children.Add(Ui.Btn("▶ Effetto CUCINA",()=>StartEffect(NexusNode.Cucina),"#275C56"));
        liveButtons.Children.Add(Ui.Btn("■ Stop CUCINA",()=>{nexusLink?.StopLiveEffect(NexusNode.Cucina);effectState.Text="Effetto cucina fermato.";},"#922C4B"));
        liveButtons.Children.Add(Ui.Btn("▶ Effetto MOBILE",()=>StartEffect(NexusNode.Mobile),"#275C56"));
        liveButtons.Children.Add(Ui.Btn("■ Stop MOBILE",()=>{nexusLink?.StopLiveEffect(NexusNode.Mobile);effectState.Text="Effetto mobile fermato.";},"#922C4B"));
        fxRoot.Children.Add(liveButtons);
        liveSpeed.ToolTip="Velocità live in ms: 100–2000. Le schede applicano comunque il limite reale.";
        fxRoot.Children.Add(Ui.T("BOOST STROBO NEXUS / VELOCITÀ LIVE (ms)",13,"#7FE7CA",true));
        fxRoot.Children.Add(liveSpeed);
        var fxSpeedButtons=new UniformGrid{Columns=3};
        foreach(int pace in new[]{100,150,340}){
            int selectedPace=pace;
            fxSpeedButtons.Children.Add(Ui.Btn(pace+" ms",()=>liveSpeed.Text=selectedPace.ToString()));
        }
        fxRoot.Children.Add(fxSpeedButtons);
        fxRoot.Children.Add(Ui.T("Lo strobo relè alterna ON/OFF. Con 100 ms per fase sono circa 5 lampi/s, non 10; valori più veloci non sono supportati. Evita flash intensi rivolti al pubblico.",11,"#E6C28A"));
        var transientFlash=Ui.Btn("▶ STROBO CUCINA · 4 s massimo",()=>{
            if(blackout||nexusLink==null||!nexusOptions.Enabled||nexusLink.Status(NexusNode.Cucina).Armed!=true){effectState.Text="Disponibile con ESP-CUCINA online e armato, anche durante AUTO.";return;}
            if(!int.TryParse(liveSpeed.Text,out int ms)||ms<100||ms>2000){effectState.Text="Inserisci 100–2000 ms.";return;}
            if(!auto){nexusManualKitchen=0;nexusManualMode=true;}nexusSceneUntil=0;
            nexusFixed=false;
            if(nexusLink.StartLiveEffect(NexusNode.Cucina,NexusPattern.StroboRele,ms,0x3f,4.0)){
                effectState.Text=$"Strobo cucina avviato a intervalli di almeno {Math.Max(ms,NexusLink.EffectiveGap(nexusLink.Status(NexusNode.Cucina)))} ms. Arresto automatico dopo 4 s; STOP disponibile.";
            }
        },"#6A4D9C");
        fxRoot.Children.Add(transientFlash);
        fxRoot.Children.Add(Ui.T("STROBO MUSICALE / MOMENTI DI DROP",14,"#7FE7CA",true));
        var rapidDrop=Toggle("Accenti ESP rapidi nei primi 1,5 s dei DROP",nexusOptions.RapidDropAccents);
        var rapidDropPace=new ComboBox{ItemsSource=new[]{100,150,200,340},
            SelectedItem=new[]{100,150,200,340}.Contains(nexusOptions.RapidDropIntervalMs)?nexusOptions.RapidDropIntervalMs:100};
        void SaveRapid(){
            nexusOptions.RapidDropAccents=rapidDrop.IsChecked==true;
            nexusOptions.RapidDropIntervalMs=rapidDropPace.SelectedItem is int pace?pace:100;
            nexusOptions.Save();nexusPlans.Clear();scoreStrip.InvalidateVisual();
        }
        rapidDrop.Checked+=(_,_)=>SaveRapid();rapidDrop.Unchecked+=(_,_)=>SaveRapid();
        rapidDropPace.SelectionChanged+=(_,_)=>SaveRapid();
        fxRoot.Children.Add(rapidDrop);
        fxRoot.Children.Add(Ui.T("Passo nei drop (ms): il minimo confermato dall'ESP prevale",12));
        fxRoot.Children.Add(rapidDropPace);
        fxRoot.Children.Add(Ui.T("La musica mantiene il clock Pulse Music. I cambi veloci sono limitati alla prima parte dei drop e non coinvolgono CH7/CH8. Per le luci DMX configura lo shutter nella Regia musicale.",11,"#E6C28A"));
        // The entire manual channel grid lives on its own sidebar page.
        nexusLiveEffectsPage=Scroll(Ui.Card(fxRoot,"#142136"));

        var fog=Ui.Stack(Ui.T("FUMO · ESP-CUCINA CH7",20,"#F1C9DB",true),
            Ui.T("SOLO contatto remoto della macchina del fumo. Mai alimentazione della macchina.",12,"#F0BBBB"));
        var fogLive=Ui.Stack(Ui.T("FUMO / CH7 · INTERVENTO LIVE",20,"#F1C9DB",true),
            Ui.T("Solo ingresso remoto della macchina. Il fumo non fa parte delle maschere luce musicali.",12,"#F0BBBB"));
        var fogEnabled=new CheckBox{Content="Autorizza cue automatici soltanto sui drop confermati",IsChecked=nexusOptions.FogOnDrops,
            Foreground=Ui.B("#E3E9F7")};
        fogEnabled.Checked+=(_,_)=>{nexusOptions.FogOnDrops=true;nexusOptions.Save();};
        fogEnabled.Unchecked+=(_,_)=>{nexusOptions.FogOnDrops=false;nexusOptions.Save();nexusLink?.StopFog();};
        fogLive.Children.Add(fogEnabled);
        var fogInterval=new CheckBox{Content="Fumo periodico durante la musica (regola «Intervallo» di NEXUS)",IsChecked=nexusOptions.FogOnInterval,Foreground=Ui.B("#E3E9F7")};
        fogInterval.Checked+=(_,_)=>{nexusOptions.FogOnInterval=true;nexusOptions.Save();};
        fogInterval.Unchecked+=(_,_)=>{nexusOptions.FogOnInterval=false;nexusOptions.Save();};
        fogLive.Children.Add(fogInterval);
        fogLive.Children.Add(Ui.T("Secondi tra due erogazioni periodiche (5–180; la pausa minima dell'ESP resta valida)",12));
        var fogEvery=Ui.Box(nexusOptions.FogIntervalSec.ToString());
        fogEvery.LostFocus+=(_,_)=>{if(int.TryParse(fogEvery.Text,out int sec)&&sec>=5&&sec<=180){nexusOptions.FogIntervalSec=sec;nexusOptions.Save();}else fogEvery.Text=nexusOptions.FogIntervalSec.ToString();};
        fogLive.Children.Add(fogEvery);
        fog.Children.Add(Ui.T("Durata richiesta (ms) · ridotta automaticamente al limite dell'ESP",12));
        var ftime=new ComboBox{ItemsSource=new[]{500,1000,2000,3000,5000},SelectedItem=nexusOptions.FogDurationMs};
        ftime.SelectionChanged+=(_,_)=>{if(ftime.SelectedItem is int v){nexusOptions.FogDurationMs=v;nexusOptions.Save();}};
        fog.Children.Add(ftime);
        fogLimitStatus.TextWrapping=TextWrapping.Wrap;
        fog.Children.Add(fogLimitStatus);
        fogLive.Children.Add(Ui.Btn("Durata drop e limite ESP · fino a 5 s",
            ()=>OpenSystemSettings("NEXUS · Fumo"),"#38516C"));
        fogLive.Children.Add(Ui.Btn("Drop CH7 · richiedi 5 secondi",()=>{
            ftime.SelectedItem=5000;
            nexusFogFeedback="Durata salvata · verifica il limite ESP in Durata drop";
        },"#38516C"));
        fogLive.Children.Add(nexusFogStatus);
        fogLive.Children.Add(Ui.T("La regia avvia CH7 solo al passaggio reale di un drop. Richiede ESP armato, collegamento approvato e pausa completata. I rifiuti ESP sono visibili qui.",11,"#AFC4D8"));
        var pause=Ui.Box("30000");
        fog.Loaded+=(_,_)=>{
            if(nexusLink?.Status(NexusNode.Cucina) is {Online:true} state)
                pause.Text=state.FogPause.ToString();
        };
        fog.Children.Add(Ui.T("Pausa fra erogazioni (minimo firmware 5000 ms)",12));fog.Children.Add(pause);
        fog.Children.Add(Ui.Btn("Configura durata e pausa ESP-CUCINA",async ()=>{
            var link=nexusLink;
            if(link==null||!nexusOperatorFogConsent){MessageBox.Show("Connetti la scheda e conferma i collegamenti CH7 per questo abbinamento.");return;}
            if(!int.TryParse(pause.Text,out int ms)){
                nexusFogFeedback="Pausa non valida";MessageBox.Show("Inserisci una pausa in millisecondi.");return;}
            var state=link.Status(NexusNode.Cucina);
            if(!state.Online||state.Armed){nexusFogFeedback="Configura CH7 con ESP-CUCINA online e disarmato";return;}
            if(ms<5000||ms>180000){nexusFogFeedback="Pausa ammessa da 5000 a 180000 ms";return;}
            if((nexusOptions.FogDurationMs>state.FogMax||ms<state.FogPause)&&
                MessageBox.Show(this,$"Impostare il limite CH7 a {nexusOptions.FogDurationMs} ms e la pausa a {ms} ms?",
                    "ESP-CUCINA",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            var rc=await link.ConfigureFogAsync(nexusOptions.FogDurationMs,ms);
            if(nexusLink==link)nexusFogFeedback="Configurazione CH7: "+NexusFogResult(rc);
        },"#38516C"));
        var confirm=new CheckBox{Content="Confermo il collegamento CH7; ricorda solo per questo ESP abbinato",
            Foreground=Ui.B("#E3E9F7"),Margin=new(0,12,0,12)};
        nexusFogConfirmCheck=confirm;
        confirm.Checked+=(_,_)=>{
            string fingerprint=string.IsNullOrWhiteSpace(nexusOptions.PairingFile)?"":NexusPairingFingerprint(nexusOptions.PairingFile);
            nexusOperatorFogConsent=fingerprint.Length>0&&nexusLink!=null;
            if(nexusOperatorFogConsent){nexusOptions.FogApprovedPairingId=fingerprint;nexusOptions.Save();}
            else confirm.IsChecked=false;
        };
        confirm.Unchecked+=(_,_)=>{
            nexusOperatorFogConsent=false;nexusOptions.FogApprovedPairingId="";nexusOptions.Save();nexusLink?.StopFog();
        };
        fogLive.Children.Add(confirm);
        fogLive.Children.Add(Ui.Btn("EROGAZIONE BREVE (1 s)",async ()=>{
            if(!nexusOperatorFogConsent){nexusFogFeedback="Collegamento CH7 non ancora confermato";return;}
            await RequestNexusFogAsync(1000,false);
        },"#38516C"));
        fogLive.Children.Add(Ui.Btn("FUMO MANUALE · max limite ESP",async ()=>{
            if(!nexusOperatorFogConsent){nexusFogFeedback="Collegamento CH7 non ancora confermato";return;}
            await RequestNexusFogHoldAsync();
        },"#38516C"));
        fogLive.Children.Add(Ui.Btn("STOP FUMO",()=>{nexusLink?.StopFog();nexusFogFeedback="STOP CH7 inviato";},"#922C4B"));
        Page("Fumo / CH7",fog);
        nexusLiveFogPage=Scroll(Ui.Card(fogLive,"#142136"));

        var safety=Ui.Stack(Ui.T("ARMO ESP",20,"#7FE7CA",true),armMode);
        var allActions=new UniformGrid{Columns=2,Margin=new Thickness(0,8,0,6)};
        allActions.Children.Add(Ui.Btn("Arma entrambe",async ()=>await ArmBoards(NexusNode.Cucina,NexusNode.Mobile),"#28584F"));
        safety.Children.Add(allActions);
        var boards=new UniformGrid{Columns=2,Margin=new Thickness(0,8,0,8)};
        void Board(NexusNode role,TextBlock details){
            var row=new UniformGrid{Columns=2};
            row.Children.Add(Ui.Btn("Arma",async ()=>await ArmBoards(role),"#28584F"));
            row.Children.Add(Ui.Btn("Disarma",async ()=>await DisarmBoard(role),"#78344B"));
            var card=Ui.Card(Ui.Stack(Ui.T(role==NexusNode.Cucina?"ESP-CUCINA":"ESP-MOBILE",15,"#EBF2FF",true),row,details));
            card.Margin=new Thickness(3);
            boards.Children.Add(card);
        }
        Board(NexusNode.Cucina,armCucina);Board(NexusNode.Mobile,armMobile);
        safety.Children.Add(armFeedback);safety.Children.Add(boards);
        safety.Children.Add(Ui.Btn("Rilascia comandi manuali e restituisci gli ESP alla regia",()=>{
            nexusManualMode=false;nexusManualKitchen=nexusManualMobile=0;nexusFixed=false;nexusSceneUntil=0;
            ReleaseNexusKeys();nexusLink?.StopLiveEffects();NexusTick();
            armFeedback.Text="Interventi manuali terminati. Armo invariato.";
        },"#38516C"));
        safety.Children.Add(Ui.T("Le maschere luce sono in esadecimale. I contatori partono dalla connessione. Una lettura può seguire la richiesta con ritardo. Il blackout ESP riguarda entrambe le schede, il DMX resta separato.",11,"#AFC4D8"));
        var extraSettings=Ui.Stack(Ui.T("USCITE EXTRA · NOMI",13,"#B7A7FF",true));
        var extraA=new CheckBox{Content=nexusOptions.ExtraKitchenName+" (CH8)",Foreground=Ui.B("#E3E9F7")};
        var extraB=new CheckBox{Content=nexusOptions.ExtraMobileName+" (CH2)",Foreground=Ui.B("#E3E9F7")};
        nexusExtraACheck=extraA;nexusExtraBCheck=extraB;
        var nameA=Ui.Box(nexusOptions.ExtraKitchenName);
        var nameB=Ui.Box(nexusOptions.ExtraMobileName);
        extraSettings.Children.Add(Ui.T("Nome uscita extra ESP-CUCINA CH8",12));extraSettings.Children.Add(nameA);
        extraSettings.Children.Add(Ui.T("Nome uscita extra ESP-MOBILE CH2",12));extraSettings.Children.Add(nameB);
        extraSettings.Children.Add(Ui.Btn("Salva nomi delle uscite extra",()=>{
            string a=nameA.Text.Trim(),b=nameB.Text.Trim();
            if(a.Length==0||a.Length>40||b.Length==0||b.Length>40){
                MessageBox.Show("Nomi extra: da 1 a 40 caratteri.");return;
            }
            nexusOptions.ExtraKitchenName=a;nexusOptions.ExtraMobileName=b;
            extraA.Content=a+" (CH8)";extraB.Content=b+" (CH2)";nexusOptions.Save();
        },"#38516C"));
        extraA.Checked+=(_,_)=>nexusExtraCucina=true;extraA.Unchecked+=(_,_)=>nexusExtraCucina=false;
        extraB.Checked+=(_,_)=>nexusExtraMobile=true;extraB.Unchecked+=(_,_)=>nexusExtraMobile=false;
        var extrasLive=Ui.Stack(Ui.T("USCITE EXTRA / SOLO MANUALE",20,"#7FE7CA",true),
            Ui.T("ESP-CUCINA CH8 ed ESP-MOBILE CH2 NON partecipano agli effetti e alla regia. I nomi si cambiano nelle Impostazioni.",12,"#AFC4D8"));
        extrasLive.Children.Add(extraA);extrasLive.Children.Add(extraB);
        extrasLive.Children.Add(Ui.T("In AUTO e BLACKOUT le uscite extra vengono spente. Verifica prima NO/NC con i carichi scollegati.",11,"#E6C28A"));
        nexusLiveExtrasPage=Scroll(Ui.Card(extrasLive,"#142136"));
        allActions.Children.Add(Ui.Btn("BLACKOUT + DISARMA NEXUS",()=>{
            nexusFixed=false;ReleaseNexusKeys();nexusSceneUntil=0;armFeedback.Text="Disarmo richiesto. Verifica le due letture.";
            nexusLink?.Blackout();nexusManualKitchen=nexusManualMobile=0;nexusManualMode=true;
            nexusExtraCucina=nexusExtraMobile=false;extraA.IsChecked=false;extraB.IsChecked=false;
        },"#922C4B"));
        safety.Children.Add(Ui.T("Gli stati luminosi mostrati sono quelli confermati dall'ESP. Una richiesta può non essere ancora eseguita.",11,"#E6C28A"));
        safety.Children.Add(new Expander{Header="Nomi extra · CH8 e CH2",Content=extraSettings,Foreground=Ui.B("#D4DBEB"),Margin=new Thickness(0,12,0,0)});
        Page("Sicurezza / extra",safety);
        return main;
    }

}
