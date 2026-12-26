using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PulseLight.Core;
namespace PulseLight;

// Native operator workspace for the existing NEXUS backend. No new player,
// no second shortcut map, and never an alternative hardware protocol.
sealed partial class ConsoleWindow {
    readonly StackPanel nexusShortcutRows=new();
    void BuildNexusOperatorPages(){
        nexusLiveOverviewPage=Scroll(Ui.Card(Ui.Stack(
            Ui.T("NEXUS / CENTRALE OPERATORE",22,"#7FE7CA",true),
            Ui.T("Lo stesso spettacolo musicale controlla DMX ed ESP32. Il comando software non garantisce lo stato del contatto: leggi sempre l'ESP.",12,"#AFC4D8"),
            NexusStatusCopy(),
            Ui.Btn("01 · Luci singole e cassoni",()=>OpenDesk("NexusLights"),"#28584F"),
            Ui.Btn("02 · Effetti e strobo relè",()=>OpenDesk("NexusEffects"),"#38516C"),
            Ui.Btn("03 · Tasti unificati DMX + ESP",()=>OpenDesk("NexusKeys"),"#38516C"),
            Ui.Btn("Regia alternativa / audio digitale",()=>OpenDesk("NexusDigital"),"#38516C"),
            Ui.Btn("04 · Fumo CH7",()=>OpenDesk("NexusFog"),"#38516C"),
            Ui.Btn("05 · Uscite extra CH8 / CH2",()=>OpenDesk("NexusExtras"),"#38516C"),
            Ui.Btn("Configurazione e limiti ESP",()=>OpenSystemSettings("NEXUS · Schede"),"#38516C"),
            Ui.T("La regia DMX rimane in 02 · Regia musicale. Le pagine NEXUS sono controlli operativi separati, non una seconda regia.",12,"#AFC4D8")
        ),"#142136"));
        nexusLiveLightsPage=BuildNexusManualLightsPage();
        nexusLiveKeysPage=BuildNexusShortcutPage();
    }
    TextBlock NexusStatusCopy(){
        var text=Ui.T("In attesa dello stato ESP",12,"#AFC4D8");
        text.TextWrapping=TextWrapping.Wrap;
        text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){
            Source=nexusStatus,Mode=System.Windows.Data.BindingMode.OneWay});
        return text;
    }
    bool NexusCanOperate(NexusNode role,out string reason){
        reason="";
        if(blackout){reason="BLACKOUT attivo";return false;}
        // The live operator is allowed to temporarily override the musical lane.
        if(!nexusOptions.Enabled){reason="Abilita la partecipazione NEXUS nelle Impostazioni";return false;}
        if(nexusLink==null||!nexusLink.Status(role).Online){reason="ESP non collegato";return false;}
        if(!nexusLink.Status(role).Armed){reason="ESP online ma non ARMATO";return false;}
        return true;
    }
    UIElement BuildNexusManualLightsPage(){
        var info=Ui.T("Il comando manuale riguarda solo la scheda scelta. Premi Ritorna alla regia per rilasciare entrambe.",12,"#7FE7CA");
        info.TextWrapping=TextWrapping.Wrap;
        var body=Ui.Stack(Ui.T("LUCI SINGOLE / ESP-CUCINA",20,"#7FE7CA",true),
            NexusStatusCopy(),info,
            Ui.T("CH1–6 · un pulsante cambia un solo canale; CH7 e CH8 esclusi",12,"#AFC4D8"));
        void ToggleChannel(int channel){
            if(!NexusCanOperate(NexusNode.Cucina,out var reason)){info.Text=reason;return;}
            nexusLink!.StopLiveEffect(NexusNode.Cucina);
            nexusFixed=false;manualRelays.Kitchen=true;nexusSceneUntil=0;nexusManualKitchen^=(byte)(1<<channel);
            NexusTick();info.Text=$"CH{channel+1} {((nexusManualKitchen&(1<<channel))!=0?"ON":"OFF")} richiesto · attendi conferma ESP";
        }
        var lightButtons=new UniformGrid{Columns=2};
        for(int channel=0;channel<6;channel++){
            int current=channel;
            lightButtons.Children.Add(Ui.Btn($"CH{channel+1} · luce {channel+1}",()=>ToggleChannel(current),"#334C69"));
        }
        body.Children.Add(lightButtons);
        var pairs=new UniformGrid{Columns=3};
        for(int bank=0;bank<3;bank++){
            int index=bank;
            pairs.Children.Add(Ui.Btn($"Cassone {bank+1}",()=>{
                if(!NexusCanOperate(NexusNode.Cucina,out var reason)){info.Text=reason;return;}
                nexusLink!.StopLiveEffect(NexusNode.Cucina);
                nexusFixed=false;manualRelays.Kitchen=true;nexusSceneUntil=0;nexusManualKitchen^=(byte)(3<<(2*index));NexusTick();
                info.Text=$"Cassone {index+1} · cambio richiesto";
            },"#28584F"));
        }
        body.Children.Add(Ui.T("TRE CASSONI / CH1+2 · CH3+4 · CH5+6",13,"#AFC4D8",true));
        body.Children.Add(pairs);
        var all=new UniformGrid{Columns=2};
        all.Children.Add(Ui.Btn("Tutte CUCINA ON",()=>{
            if(!NexusCanOperate(NexusNode.Cucina,out var reason)){info.Text=reason;return;}
            nexusLink!.StopLiveEffect(NexusNode.Cucina);nexusFixed=false;manualRelays.Kitchen=true;nexusSceneUntil=0;nexusManualKitchen=63;NexusTick();info.Text="CUCINA ON richiesta";
        },"#28584F"));
        all.Children.Add(Ui.Btn("Tutte CUCINA OFF",()=>{
            if(nexusLink==null){info.Text="ESP non collegato";return;}
            nexusLink.StopLiveEffect(NexusNode.Cucina);nexusFixed=false;manualRelays.Kitchen=true;nexusSceneUntil=0;nexusManualKitchen=0;NexusTick();info.Text="CUCINA OFF richiesta";
        },"#922C4B"));
        body.Children.Add(all);
        body.Children.Add(Ui.T("ESP-MOBILE · CH1 comanda insieme quattro lampade",13,"#AFC4D8",true));
        var mobile=new UniformGrid{Columns=2};
        mobile.Children.Add(Ui.Btn("MOBILE ON",()=>{
            if(!NexusCanOperate(NexusNode.Mobile,out var reason)){info.Text=reason;return;}
            nexusLink!.StopLiveEffect(NexusNode.Mobile);nexusFixed=false;manualRelays.Mobile=true;nexusSceneUntil=0;nexusManualMobile=1;NexusTick();info.Text="MOBILE ON richiesta";
        },"#28584F"));
        mobile.Children.Add(Ui.Btn("MOBILE OFF",()=>{
            if(nexusLink==null){info.Text="ESP non collegato";return;}
            nexusLink.StopLiveEffect(NexusNode.Mobile);nexusFixed=false;manualRelays.Mobile=true;nexusSceneUntil=0;nexusManualMobile=0;NexusTick();info.Text="MOBILE OFF richiesta";
        },"#922C4B"));
        body.Children.Add(mobile);
        body.Children.Add(Ui.Btn("↩ Ritorna alla regia / rilascia controllo ESP",()=>{
            nexusFixed=false;nexusManualMode=false;nexusManualKitchen=nexusManualMobile=0;
            ReleaseNexusKeys();nexusLink?.StopLiveEffects();NexusTick();
            info.Text="Controllo ESP restituito a regia / scena d'attesa";
        },"#28584F"));
        body.Children.Add(Ui.T("Il tasto OFF non disarma la scheda; per sicurezza fisica usa Armo ESP / Disarma.",11,"#E6C28A"));
        return Scroll(Ui.Card(body,"#142136"));
    }
    UIElement BuildNexusShortcutPage(){
        var actionNames=new List<(string Title,string Target)>{
            ("CUCINA · luce 1", "C1"),("CUCINA · luce 2", "C2"),("CUCINA · luce 3", "C3"),
            ("CUCINA · luce 4", "C4"),("CUCINA · luce 5", "C5"),("CUCINA · luce 6", "C6"),
            ("CUCINA · cassone 1","G1"),("CUCINA · cassone 2","G2"),("CUCINA · cassone 3","G3"),
            ("MOBILE · gruppo", "M1"),("TUTTE LUCI · mentre premuto","ALL"),
            ("TUTTE FISSE · ON / OFF","ALL_FIXED"),
            ("STROBO DMX · impulso","DMX_PULSE"),
            ("STROBO DMX · mentre premuto","DMX_FLASH"),
            ("STROBO DMX · impulso PAR","DMX_PAR"),
            ("STROBO DMX · impulso teste confermate","DMX_HEADS"),
            ("STROBO DMX · ferma impulso manuale","DMX_RELEASE"),
            ("STROBO DMX + ESP · mentre premuto","DUAL_FLASH"),
            ("FLASH ESP · mentre premuto (max 4 s)","FLASH"),("STOP NEXUS","STOP")
        };
        actionNames.AddRange(Enum.GetValues<NexusPattern>()
            .Where(x=>x!=NexusPattern.Automatic).Select(x=>("FX · "+x,"FX:"+x)));
        var keys=new ComboBox{ItemsSource="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c=>c.ToString()).ToArray(),SelectedIndex=0,MinHeight=36};
        var actions=new ComboBox{ItemsSource=actionNames.Select(x=>x.Title).ToArray(),SelectedIndex=0,MinHeight=36};
        var status=Ui.T("Le associazioni condividono la tastiera DMX: una lettera può eseguire una sola azione.",12,"#AFC4D8");
        status.TextWrapping=TextWrapping.Wrap;
        var body=Ui.Stack(Ui.T("TASTI / PERFORMANCE NEXUS",20,"#7FE7CA",true),
            Ui.T("Associa luci singole, cassoni, effetti o flash ai tasti A–Z / 0–9. ESC resta blackout. TUTTE FISSE resta attivo dopo il rilascio. Premi ancora per tornare alla regia o spegnere in manuale.",12,"#AFC4D8"),
            Ui.T("Tasto",12),keys,Ui.T("Azione",12),actions,status);
        body.Children.Add(Ui.Btn("Assegna / sostituisci tasto",()=>{
            if(keys.SelectedItem is not string key||actions.SelectedIndex<0)return;
            bool used=show.Shortcuts.Any(s=>s.Key==key)||show.Scenes.Any(s=>s.Key==key);
            if(used&&MessageBox.Show(this,$"Il tasto {key} è già assegnato (anche nel sistema DMX). Sostituirlo?", "Unica tastiera",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var old=show.Shortcuts.ToList();var oldScenes=show.Scenes.Select(s=>(Scene:s,Key:s.Key)).ToArray();
            try{
                ShortcutMap.Assign(show,key,null,new FxShortcut{Kind=ShortcutKind.Nexus,Target=actionNames[actions.SelectedIndex].Target});
                if(!SaveNow()){
                    show.Shortcuts=old;
                    foreach(var item in oldScenes)item.Scene.Key=item.Key;
                    status.Text="Assegnazione annullata: configurazione non salvata.";return;
                }
                RefreshShortcuts();RefreshNexusShortcutRows();status.Text=$"Tasto {key} assegnato. I tasti DMX rimangono nel registro condiviso.";
            }catch(Exception e){show.Shortcuts=old;foreach(var item in oldScenes)item.Scene.Key=item.Key;status.Text=e.Message;}
        },"#28584F"));
        body.Children.Add(Ui.Btn("Importa tasti classici NEXUS (solo tasti liberi)",()=>{
            var defaults=new[]{
                (Key:"1",Target:"G1"),(Key:"2",Target:"G2"),(Key:"3",Target:"G3"),
                (Key:"4",Target:"C1"),(Key:"5",Target:"C2"),(Key:"6",Target:"C3"),
                (Key:"7",Target:"C4"),(Key:"8",Target:"C5"),(Key:"9",Target:"C6"),
                (Key:"0",Target:"M1"),(Key:"A",Target:"ALL")};
            var old=show.Shortcuts.ToList();int added=0;
            try{
                foreach(var entry in defaults){
                    if(show.Shortcuts.Any(s=>s.Key==entry.Key)||show.Scenes.Any(s=>s.Key==entry.Key))continue;
                    ShortcutMap.Assign(show,entry.Key,null,new FxShortcut{Kind=ShortcutKind.Nexus,Target=entry.Target});
                    added++;
                }
                if(added>0&&!SaveNow()){show.Shortcuts=old;status.Text="Importazione annullata: salvataggio non riuscito.";return;}
                RefreshShortcuts();RefreshNexusShortcutRows();
                status.Text=$"Importati {added} tasti NEXUS liberi. Nessuna scena o scorciatoia DMX sovrascritta.";
            }catch(Exception e){show.Shortcuts=old;status.Text="Importazione annullata: "+e.Message;}
        },"#28584F"));
        body.Children.Add(Ui.Btn("Apri la configurazione DMX dei tasti",()=>OpenSystemSettings("DMX · Scorciatoie"),"#38516C"));
        body.Children.Add(Ui.T("ASSEGNAZIONI NEXUS ATTIVE",13,"#B7A7FF",true));
        body.Children.Add(nexusShortcutRows);
        body.Children.Add(Ui.T("CH7 (fumo) e CH8 (extra) non sono azioni da tastiera: restano fuori dai comandi musicali.",11,"#E6C28A"));
        RefreshNexusShortcutRows();
        return Scroll(Ui.Card(body,"#142136"));
    }
    void RefreshNexusShortcutRows(){
        nexusShortcutRows.Children.Clear();
        var items=show.Shortcuts.Where(x=>x.Kind==ShortcutKind.Nexus).OrderBy(x=>x.Key).ToArray();
        if(items.Length==0){nexusShortcutRows.Children.Add(Ui.T("Nessun tasto NEXUS assegnato",11,"#AFC4D8"));return;}
        foreach(var item in items){
            string key=item.Key;
            var bar=new WrapPanel();
            bar.Children.Add(Ui.T($"[{key}]  {item.Target}",13,"#E9EAF4",true));
            bar.Children.Add(Ui.Btn("Rimuovi",()=>{
                var saved=show.Shortcuts.ToList();ShortcutMap.Remove(show,key);
                if(!SaveNow()){show.Shortcuts=saved;return;}
                RefreshShortcuts();RefreshNexusShortcutRows();
            },"#922C4B"));
            nexusShortcutRows.Children.Add(Ui.Card(bar,"#1B2B40"));
        }
    }
}
