using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    readonly ContentControl workspaceBody=new();
    StudioWorkspace? studioWorkspace;
    UIElement? liveWorkspace;
    readonly Dictionary<string,Button> workspaceNav=new();
    UIElement BuildNavigation(){
        var rail=new StackPanel{Margin=new Thickness(0,0,10,0)};
        rail.Children.Add(Ui.T("POSTAZIONE / 2 FINESTRE",11,"#88AFCA",true));
        StackPanel activeGroup=rail;
        void Nav(string key,string title,string hint){
            var b=Ui.Btn(title,()=>OpenDesk(key));
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.MinHeight=43;b.Padding=new Thickness(12,9,10,9);b.Margin=new Thickness(0,4,0,0);
            b.ToolTip=hint;
            workspaceNav[key]=b;activeGroup.Children.Add(b);
        }
        var second=Ui.Btn("▣  Console 2 / separa regia",OpenOperatorMonitor,"#275C56");
        second.HorizontalContentAlignment=HorizontalAlignment.Left;
        second.ToolTip="Seconda finestra operatore collegata alla stessa sessione";
        rail.Children.Add(second);
        var dmxPages=new StackPanel();
        rail.Children.Add(new Expander{Header="PULSE / DMX · palco, musica ed effetti",IsExpanded=true,
            Foreground=Ui.B("#C9BEFF"),Content=dmxPages,Margin=new Thickness(0,8,0,4)});
        activeGroup=dmxPages;
        Nav("Live","01  Palco / Live","Preview DMX e ESP32, selezione, posizione e rotazione");
        Nav("Regia","02  Regia musicale","PulseLight è l'unico motore musicale");
        Nav("Musica","03  Coda / Analisi","Preparazione brani e timecode");
        Nav("Effetti","04  FX / Performance","Effetti DMX e interventi live");
        Nav("Scene","05  Scene / Look","Scene condivise e richiamo live");
        var espPages=new StackPanel();
        rail.Children.Add(new Expander{Header="NEXUS / ESP32 · luci, effetti, tasti",IsExpanded=true,
            Foreground=Ui.B("#7FE7CA"),Content=espPages,Margin=new Thickness(0,9,0,4)});
        activeGroup=espPages;
        Nav("NexusOverview","06  ESP · Console","Stati reali delle schede, accesso ai controlli senza duplicare la regia");
        Nav("NexusLights","07  ESP · Luci","Sei canali cucina e gruppo mobile, indipendenti dai DMX");
        Nav("NexusEffects","08  ESP · Effetti","Effetti NEXUS, strobo relè e velocità live");
        Nav("NexusKeys","09  Tasti · DMX + ESP","Scorciatoie condivise per luce, effetti e strobo dei due sistemi");
        Nav("NexusFog","10  ESP · Fumo","Comando remoto CH7 e cue musicali protetti");
        Nav("NexusExtras","11  ESP · Extra","CH8 cucina e CH2 mobile fuori dalla regia");
        Nav("NexusDigital","12  Regia · Audio digitale","Ascolto WASAPI e fallback automatico ESP / DMX");
        var sep=Ui.T("SISTEMA",11,"#88AFCA",true);sep.Margin=new Thickness(5,20,0,4);rail.Children.Add(sep);
        var settings=Ui.Btn("⚙  Impostazioni",()=>OpenSystemSettings("Panoramica"),"#28584F");
        settings.HorizontalContentAlignment=HorizontalAlignment.Left;settings.MinHeight=42;
        rail.Children.Add(settings);
        var about=Ui.Btn("Informazioni",ShowAbout);about.HorizontalContentAlignment=HorizontalAlignment.Left;rail.Children.Add(about);
        var credit=Ui.T(ReleaseInfo.Credit,10,"#819DB4");credit.Margin=new Thickness(8,12,4,8);rail.Children.Add(credit);
        OpenDesk("Live");
        return new ScrollViewer{Content=rail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    }
    void HighlightStudioPage(int i){string name=new[]{"Partitura","Libreria","Assegnazioni","Temi"}[i];foreach(var b in workspaceNav)b.Value.Background=Ui.B(b.Key==name?"#5945B6":"#293249");
        // Move focus out of the previous (possibly detached) page.
        if(workspaceNav.TryGetValue(name,out var nav)&&nav.IsLoaded)nav.Focus();}
    StudioWorkspace EnsureStudio(){
        if(studioWorkspace!=null)return studioWorkspace;
        var studio=new StudioWorkspace(StudioComposer.DefaultAssignments(show.Fixtures));
        studio.PageChanged+=HighlightStudioPage;
        return studioWorkspace=studio;
    }
    void OpenDesk(string name){
        if(name=="Gruppi"){OpenSystemSettings("PulseLight / DMX");return;}
        if(name=="GruppiAB"){OpenSystemSettings("PulseLight / DMX");return;}
        if(name=="Nexus"){name="NexusOverview";}
        if(name is "DMX" or "Laser" or "Palco" or "Tasti" or "MusicSettings"){
            OpenSystemSettings(name=="MusicSettings"?"Regia / preferenze":"PulseLight / DMX");return;
        }
        int studioPage=name switch{"Partitura"=>0,"Libreria"=>1,"Assegnazioni"=>2,"Temi"=>3,_=>-1};
        if(studioPage>=0){var studio=EnsureStudio();workspaceBody.Content=studio;studio.Navigate(studioPage);}
        else{studioWorkspace?.PausePreview();if(liveWorkspace!=null)workspaceBody.Content=liveWorkspace;ShowLivePage(name);}
        foreach(var b in workspaceNav)b.Value.Background=Ui.B(b.Key==name?"#5945B6":"#293249");
        // Move focus out of the previous (possibly detached) page.
        if(workspaceNav.TryGetValue(name,out var nav)&&nav.IsLoaded)nav.Focus();
    }
    async Task OpenPreparedStudioAsync(){var plan=CurrentPlan();if(plan==null){MessageBox.Show("Prepara prima il brano.");return;}OpenDesk("Partitura");await EnsureStudio().UsePreparedAsync(plan,StudioComposer.DefaultAssignments(show.Fixtures));}
}
