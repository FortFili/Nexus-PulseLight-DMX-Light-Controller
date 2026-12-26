using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using PulseLight.Core;

namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly ContentControl deskBody=new();
    readonly TextBlock deskHeading=Ui.T("CONTROLLI",13,"#A99AFB",true);
    readonly Dictionary<Preset,Button> effectTiles=new();
    readonly StackPanel deckLayersPanel=new();
    readonly TextBlock deckSelection=Ui.T("",11,"#9AAAC4");
    readonly TextBlock deckActive=Ui.T("Nessun preset attivo",12,"#A7B6D1",true);
    readonly ComboBox deckScope=Choose("Selezione corrente","Tutti i dispositivi","Solo PAR","Solo teste","Gruppo A","Gruppo B","Gruppo C");
    readonly Slider deckTempo=new(){Minimum=30,Maximum=180,Value=90,IsSnapToTickEnabled=true,TickFrequency=1};
    readonly Slider deckLevel=new(){Minimum=0,Maximum=100,Value=45,IsSnapToTickEnabled=true,TickFrequency=1};
    readonly CheckBox deckMotion=Toggle("Consenti movimento teste",false), deckCustom=Toggle("Palette personalizzata",false);
    readonly TextBox deckColorA=Ui.Box("#FF4000"),deckColorB=Ui.Box("#7040FF"),favoriteName=Ui.Box();
    readonly ComboBox favoriteList=new(){DisplayMemberPath="Name",Margin=new(0,4,0,4)};
    readonly Dictionary<int,TextBox> patchBoxes=new();
    Expander? directControls;
    UIElement? livePage,controlPage,effectPage,scenePage,patchPage,musicPage,regiaPage,shortcutPage,orientationPage,laserPage,choreoPage;
    UIElement? nexusLiveOverviewPage,nexusLiveLightsPage,nexusLiveEffectsPage,nexusLiveKeysPage,nexusLiveFogPage,nexusLiveExtrasPage,nexusLiveDigitalPage;
    Preset chosenPreset=Preset.GroupWave;
    LiveEffectClock? deckEditClock;
    bool loadingDeck;
    readonly TextBlock deckEditStatus=Ui.T("Seleziona un preset per applicarlo direttamente",11,"#9AAAC4");
    void UpdateRunningDeck(){
        if(loadingDeck||blackout||deckEditClock==null)return;
        int i=fxLayers.FindIndex(x=>ReferenceEquals(x.PhaseClock,deckEditClock));
        if(i<0){deckEditClock=null;return;}
        var layer=fxLayers[i];string[] colors=[];
        if(deckCustom.IsChecked==true){
            if(!EffectFavorite.ValidColor(deckColorA.Text.Trim())||!EffectFavorite.ValidColor(deckColorB.Text.Trim())){deckEditStatus.Text="Palette incompleta · mantengo i colori attuali";return;}
            colors=[deckColorA.Text.Trim().ToUpperInvariant(),deckColorB.Text.Trim().ToUpperInvariant()];if(layer.Colors.Length==1&&colors[0]==layer.Colors[0]&&colors[1]==layer.Colors[0])colors=layer.Colors;
        }
        fxLayers[i]=layer with{Bpm=(int)deckTempo.Value,Level=(int)deckLevel.Value,Colors=colors,Sync=syncLiveFx.IsChecked==true,Motion=layer.Motion&&deckMotion.IsChecked==true};
        deckEditStatus.Text=$"LIVE · {EffectMeta(layer.Preset).Title} · {layer.Ids.Length} unità · modifiche immediate";
    }
    void BindDeckEdits(){
        deckTempo.ValueChanged+=(_,_)=>UpdateRunningDeck();deckLevel.ValueChanged+=(_,_)=>UpdateRunningDeck();
        deckColorA.TextChanged+=(_,_)=>UpdateRunningDeck();deckColorB.TextChanged+=(_,_)=>UpdateRunningDeck();
        foreach(var box in new[]{deckCustom,syncLiveFx,deckMotion}){box.Checked+=(_,_)=>UpdateRunningDeck();box.Unchecked+=(_,_)=>UpdateRunningDeck();}
        deckScope.SelectionChanged+=(_,_)=>{if(!loadingDeck)deckEditStatus.Text="Destinazione del prossimo preset · gli FX attivi restano sulle loro luci";};
    }
    readonly CheckBox parallelFx=Toggle("Aggiungi FX parallelo (altre luci indipendenti)",true);

    UIElement BuildControlDesk()
    {
        var root=new Grid();root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
        var heading=Ui.Stack(deskHeading,deckSelection);Ui.At(root,heading,0);Ui.At(root,deskBody,1);
        controlPage=null;
        scenePage=Scroll(Ui.Stack(Ui.T("LOOK / SCENE SALVATE",19,"#C7BAFF",true),Ui.T("Salva un look, richiamalo live senza fermare Auto Show. I look completi possono essere usati anche per sezioni musicali e transizioni; quelli parziali sono per il live. Durante Auto Show conserva il movimento automatico.",12,"#AABBD4"),Ui.T("Nome scena",12),sceneName,Ui.T("Tasto A-Z / 0-9 (facoltativo)",12),sceneKey,sceneOnlyScope,Ui.Btn("Salva scena corrente",Capture,"#5340A6"),scenePanel));
        effectPage=BuildEffectPage();controlPage=Scroll(Ui.Stack(Ui.T("CONTROLLO DISPOSITIVI",19,"#F1EEFF",true),Ui.T("Seleziona le unità sul palco. Colore e intensità live; calibrazione e controlli fisici separati dalla regia.",12,"#AABBD4"),directControls!));musicPage=BuildMusicPage();nexusSettingsPage=BuildNexusSettingsPage();BuildNexusOperatorPages();nexusLiveDigitalPage=BuildDigitalFallbackPage();regiaPage=BuildAutoVisualPage();patchPage=BuildPatchPage();shortcutPage=BuildShortcutPage();orientationPage=BuildOrientationPage();laserPage=BuildLaserPage();LoadChoreo();RefreshRoutingScopes();livePage=BuildLiveShowDesk();ShowLivePage("Effetti");return root;
    }
    static ScrollViewer Scroll(UIElement content)=>new(){Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    void ShowLivePage(string name){deskHeading.Text=name switch{"Live"=>"POSTAZIONE / SPETTACOLO","Controlli"=>"PALCO / DISPOSITIVI","Effetti"=>"LIVE / EFFETTI","Scene"=>"LIVE / LOOK","Musica"=>"MUSICA / PREPARAZIONE","MusicSettings"=>"MUSICA / IMPOSTAZIONI","Regia"=>"MUSICA / DIREZIONE","Tasti"=>"CONFIG / TASTIERA","Palco"=>"CONFIG / CALIBRAZIONE","Laser"=>"CONFIG / MODULO","Nexus"=>"NEXUS / ESP32","NexusOverview"=>"NEXUS / CENTRALE LIVE","NexusLights"=>"NEXUS / LUCI SINGOLE","NexusEffects"=>"NEXUS / EFFETTI LIVE","NexusKeys"=>"TASTIERA / DMX + ESP UNIFICATI","NexusDigital"=>"REGIA / ASCOLTO DIGITALE","Coreografie"=>"MUSICA / COREOGRAFIE","NexusFog"=>"NEXUS / FUMO CH7","NexusExtras"=>"NEXUS / USCITE EXTRA",_=>"CONFIG / PATCH"};deskBody.Content=name switch{"Live"=>livePage,"Effetti"=>effectPage,"Musica"=>musicPage,"Strobo"=>effectPage,"MusicSettings"=>musicSettingsPage,"Regia"=>regiaPage,"Controlli"=>controlPage,"Scene"=>scenePage,"Tasti"=>shortcutPage,"Palco"=>orientationPage,"Laser"=>laserPage,"Nexus"=>nexusLiveOverviewPage,"NexusOverview"=>nexusLiveOverviewPage,"NexusLights"=>nexusLiveLightsPage,"NexusEffects"=>nexusLiveEffectsPage,"NexusKeys"=>shortcutPage,"NexusDigital"=>nexusLiveDigitalPage,"NexusFog"=>nexusLiveFogPage,"NexusExtras"=>nexusLiveExtrasPage,"Coreografie"=>choreoPage??=BuildChoreoPage(),_=>patchPage};if(name=="Controlli"&&directControls!=null){deckScope.SelectedIndex=0;directControls.IsExpanded=true;directControls.BringIntoView();}if(name=="DMX")SyncPatchBoxes();if(name=="Tasti"){RefreshShortcuts();LoadShortcutEditor();}if(name=="Palco")RefreshOrientation();if(name=="NexusKeys"){RefreshShortcuts();LoadShortcutEditor();}if(name=="NexusDigital")RefreshDigitalStatus();}
    void UpdateDeckSelection(){deckSelection.Text=selected.Count==1?$"SELEZIONE  /  {show.Fixtures.First(f=>selected.Contains(f.Id)).Name}":$"SELEZIONE  /  {selected.Count} UNITÀ";}
    static (string Title,string Detail,string Accent) EffectMeta(Preset p)=>p switch{
        Preset.Solid=>("STATIC","Colore uniforme","#4C9EFF"),Preset.Breathe=>("BREATHE","Respiro morbido","#A78BFA"),Preset.ColorDrift=>("CHROMA","Dissolvenza RGB","#ED79C6"),Preset.GroupWave=>("A / B / C WAVE","Gruppi fisici","#38C4CE"),Preset.AlternatePar=>("ODD / EVEN","PAR + teste opposte","#A78BFA"),Preset.Chase=>("CHASE","Inseguimento","#F0AB60"),Preset.MirrorSweep=>("MIRROR","Sweep teste","#68B8FF"),Preset.MirrorOrbit=>("ORBIT","Pan + tilt","#67D5B3"),Preset.RingChase=>("HALO","Anello RGB","#F3C266"),Preset.Ambient=>("LOUNGE","Atmosfera lenta","#7A9EFF"),Preset.ColorCross=>("CROSSFADE","Dissolvenza A/B","#7A9EFF"),Preset.Pendulum=>("PENDULUM","Tilt speculare","#67D5B3"),Preset.Fan=>("FAN","Ventaglio teste","#68B8FF"),Preset.ZoneCascade=>("CASCADE","Onda spaziale","#38C4CE"),Preset.FigureEight=>("FIGURE 8","Pan + tilt a otto","#67D5B3"),Preset.RelaySingle=>("RELAY","Staffetta singola","#F0AB60"),Preset.PairExchange=>("PAIR","Risposta a coppie","#A78BFA"),Preset.CenterBloom=>("BLOOM","Apertura dal centro","#38C4CE"),Preset.WhiteWash=>("WHITE","Bianco nativo RGBW","#E7EAF7"),Preset.WarmSweep=>("WARM","Ambra / rosso","#F0AB60"),Preset.HeadAnswer=>("HEAD ANSWER","Risposta teste","#68B8FF"),Preset.ColorSplit=>("COLOR SPLIT","Colore A/B","#E87BB5"),Preset.ReverseRibbon=>("REVERSE","Nastro inverso","#38C4CE"),Preset.OuterFrame=>("OUTER FRAME","Cornice simmetrica","#F0AB60"),Preset.SideDialogue=>("DIALOGUE","Risposta morbida A/B","#A78BFA"),Preset.TwinArc=>("TWIN ARC","Archi delle teste","#68B8FF"),Preset.CrossTilt=>("CROSS TILT","Tilt incrociato","#67D5B3"),Preset.HeadFocus=>("HEAD FOCUS","Teste in primo piano","#E7EAF7"),Preset.FrontFill=>("FRONT FILL","PAR e sfondo","#F0AB60"),Preset.ParRibbon=>("PAR RIBBON","Staffetta di colore","#38C4CE"),Preset.BassKick=>("BASS KICK","Impulsi a ritmo","#F0AB60"),Preset.PrismShift=>("PRISM","Colori alternati","#A78BFA"),Preset.SideCut=>("SIDE CUT","Tagli A/B/C","#38C4CE"),Preset.HeadWeave=>("HEAD WEAVE","Teste intrecciate","#68B8FF"),_=>("FINALE","Show dinamico","#E87BB5")};
    static Canvas EffectIcon(Preset p,string color)
    {
        var icon=new Canvas{Width=29,Height=27,VerticalAlignment=VerticalAlignment.Center};var brush=Ui.B(color);
        void Dot(double x,double y,double size,double opacity=1){var e=new Ellipse{Width=size,Height=size,Fill=brush,Opacity=opacity};Canvas.SetLeft(e,x);Canvas.SetTop(e,y);icon.Children.Add(e);}
        void StrokeLine(double x,double y,double xx,double yy,double opacity=1){icon.Children.Add(new Line{X1=x,Y1=y,X2=xx,Y2=yy,Stroke=brush,StrokeThickness=2,Opacity=opacity,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});}
        if(p is Preset.RingChase or Preset.MirrorOrbit){for(int i=0;i<8;i++){double a=i*Math.PI/4;Dot(12+9*Math.Cos(a),11+9*Math.Sin(a),4,.35+.65*i/7);}if(p==Preset.MirrorOrbit)Dot(12,11,5);}
        else if(p==Preset.MirrorSweep){StrokeLine(3,8,25,8);StrokeLine(3,8,8,3);StrokeLine(3,8,8,13);StrokeLine(25,19,3,19);StrokeLine(25,19,20,14);StrokeLine(25,19,20,24);}
        else if(p is Preset.GroupWave or Preset.AlternatePar or Preset.Chase){for(int i=0;i<5;i++)Dot(1+i*5.7,9,4.7,p==Preset.Chase?(i+1)/5.0:i%2==0?1:.25);}
        else if(p==Preset.Solid){Dot(5,4,18);}
        else{for(int i=0;i<5;i++){double h=p==Preset.Finale?5+((i*7)%17):5+15*Math.Sin((i+1)*Math.PI/6);StrokeLine(3+i*5.5,13-h/2,3+i*5.5,13+h/2,.55+i*.1);}}
        return icon;
    }
    UIElement BuildEffectPage()
    {
        var root=new Grid();root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});
        syncLiveFx.IsChecked=show.LiveFxSync;syncLiveFx.Checked+=(_,_)=>{if(!loadingDeck)show.LiveFxSync=true;};syncLiveFx.Unchecked+=(_,_)=>{if(!loadingDeck)show.LiveFxSync=false;};
        var top=Ui.Stack(Ui.T("FX / PERFORMANCE",19,"#F1EEFF",true),deckActive,deckEditStatus);Ui.At(root,top,0);
        var body=new StackPanel{Margin=new(0,5,0,5)};
        directControls=new Expander{Header="Controllo diretto · singolo / selezione",Content=Ui.Card(Ui.Stack(selection,inspector)),Foreground=Ui.B("#DCE5F8"),Margin=new(0,0,0,8)};
        deckScope.Margin=new(0,3,0,6);
        body.Children.Add(LiveCard("01 / DESTINAZIONE E MIX",deckScope,parallelFx,syncLiveFx));
        var controls=new Grid{Margin=new(0,0,0,5)};controls.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});controls.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});var tempoLabel=Ui.T("90 BPM",12,"#D5C9FF",true);var levelLabel=Ui.T("45% INTENSITÀ",12,"#D5C9FF",true);deckTempo.ValueChanged+=(_,_)=>tempoLabel.Text=$"{deckTempo.Value:0} BPM";deckLevel.ValueChanged+=(_,_)=>levelLabel.Text=$"{deckLevel.Value:0}% INTENSITÀ";Ui.At(controls,Ui.Stack(tempoLabel,deckTempo),0);var dimBox=Ui.Stack(levelLabel,deckLevel);dimBox.Margin=new(9,0,0,0);Ui.At(controls,dimBox,0,1);body.Children.Add(LiveCard("02 / PARAMETRI LIVE",controls,Ui.T("Con beat attivo il BPM segue il brano; altrimenti usa il valore manuale.",11,"#9AAAC4")));
        body.Children.Add(LiveCard("03 / MIXER FX ATTIVI",deckLayersPanel));
        foreach(var section in new[]{("COLORI / ATMOSFERA",new[]{Preset.Solid,Preset.Breathe,Preset.ColorDrift,Preset.ColorCross,Preset.ColorSplit,Preset.FrontFill,Preset.PrismShift}),("GRUPPI / RITMO",new[]{Preset.GroupWave,Preset.AlternatePar,Preset.Chase,Preset.ZoneCascade,Preset.RelaySingle,Preset.ParRibbon,Preset.PairExchange,Preset.CenterBloom,Preset.ReverseRibbon,Preset.OuterFrame,Preset.SideDialogue,Preset.BassKick,Preset.SideCut}),("TESTE / MOVIMENTO",new[]{Preset.MirrorSweep,Preset.MirrorOrbit,Preset.Pendulum,Preset.FigureEight,Preset.HeadAnswer,Preset.TwinArc,Preset.CrossTilt,Preset.HeadFocus,Preset.HeadWeave}),("LOOK / SPECIALI",new[]{Preset.Ambient,Preset.Fan,Preset.RingChase,Preset.Finale,Preset.WhiteWash,Preset.WarmSweep})}){var tiles=new UniformGrid{Columns=2};foreach(var p in section.Item2){var meta=EffectMeta(p);var b=Ui.Btn("",()=>{chosenPreset=p;StartDeckEffect();});b.Margin=new(2);b.MinHeight=56;var tile=new StackPanel{Orientation=Orientation.Horizontal};tile.Children.Add(EffectIcon(p,meta.Accent));var txt=Ui.Stack(Ui.T(meta.Title,11,"#F1F4FF",true),Ui.T(meta.Detail,9,"#ABBAD2"));txt.Margin=new(4,0,0,0);tile.Children.Add(txt);b.Content=tile;b.ToolTip=Effects.Label(p);effectTiles[p]=b;tiles.Children.Add(b);}body.Children.Add(new Expander{Header=section.Item1,Content=tiles,IsExpanded=section.Item1=="COLORI / ATMOSFERA"||section.Item1=="GRUPPI / RITMO",Foreground=Ui.B("#DCE5F8"),Margin=new(0,4,0,6)});}
        var personalization=new Expander{Header="Personalizza · colori e movimento",Foreground=Ui.B("#DCE5F8"),Margin=new(0,9,0,5)};
        var pers=Ui.Stack(deckCustom,Ui.T("Due colori HEX (es. #FF0000 / #0000FF)",11,"#9AAAC4"));var colorRow=new UniformGrid{Columns=2};colorRow.Children.Add(deckColorA);colorRow.Children.Add(deckColorB);pers.Children.Add(colorRow);
        var swatches=new WrapPanel();foreach(string c in new[]{"#FF0000","#00FF00","#0000FF","#FF00FF","#00FFFF","#FFB000","#FFFFFF"}){var b=Ui.Btn("",()=>{loadingDeck=true;try{deckCustom.IsChecked=true;deckColorA.Text=deckColorB.Text;deckColorB.Text=c;}finally{loadingDeck=false;}UpdateRunningDeck();},c);b.Width=30;b.Height=25;b.ToolTip=c;swatches.Children.Add(b);}pers.Children.Add(swatches);pers.Children.Add(deckMotion);pers.Children.Add(Ui.T("Intensità, velocità e palette si aggiornano dal vivo. Per abilitare il movimento seleziona nuovamente il preset con armo valido.",11,"#AABBD4"));personalization.Content=pers;body.Children.Add(personalization);
        var fav=new Expander{Header="I miei effetti · salva e richiama",Foreground=Ui.B("#DCE5F8"),Margin=new(0,4,0,5)};
        var favBody=Ui.Stack(Ui.T("Nome del preset personalizzato",11),favoriteName,Ui.Btn("+ Salva configurazione FX",SaveFavorite,"#5340A6"),favoriteList);var favActions=new UniformGrid{Columns=2};favActions.Children.Add(Ui.Btn("Richiama",()=>{if(favoriteList.SelectedItem is EffectFavorite){LoadFavorite();StartDeckEffect();}}));favActions.Children.Add(Ui.Btn("Elimina",DeleteFavorite));favBody.Children.Add(favActions);fav.Content=favBody;body.Children.Add(fav);RefreshFavorites();
        body.Children.Add(new Expander{Header="Accenti e strobo · controlli fisici",Foreground=Ui.B("#DCE5F8"),Content=Ui.Card(Ui.Stack(Ui.T("Destinazione: selezione FX sopra. Protezioni di sessione invariate.",11,"#AABBD4"),Ui.Btn("Strobo manuale",()=>StartManualStrobe(ScopeIds()),"#74543B"),Ui.Btn("Ferma impulso manuale",StopStrobeButton,"#922C4B"),Ui.Btn("Configura strobo",()=>OpenDesk("MusicSettings")),Ui.Btn("Gruppi e ruoli",CustomRouting,"#38516C")))});
        Ui.At(root,Scroll(body),1);
        var actions=new UniformGrid{Columns=2};var releaseSelected=Ui.Btn("Auto sulla destinazione",StopScopeFx,"#285E63");releaseSelected.ToolTip="Rimuove solo gli interventi manuali sulla destinazione FX; non ferma la regia";actions.Children.Add(releaseSelected);var releaseAll=Ui.Btn("Auto su tutto",ReturnLiveToAuto,"#285E63");releaseAll.ToolTip="Rimuove tutti gli interventi manuali; regia o fondo LED rimangono attivi";actions.Children.Add(releaseAll);Ui.At(root,actions,2);BindDeckEdits();UpdateDeckActive();return root;
    }
    void RefreshDeckLayers(){
        deckLayersPanel.Children.Clear();
        if(fxLayers.Count==0){deckLayersPanel.Children.Add(Ui.T("Nessun livello FX · scegli un preset qui sotto",11,"#9AAAC4"));}
        foreach(var current in fxLayers){var clockRef=current.PhaseClock;
            var row=new DockPanel{Margin=new(0,2,0,2)};
            var release=Ui.Btn("Rilascia",()=>{var l=fxLayers.FirstOrDefault(x=>ReferenceEquals(x.PhaseClock,clockRef));if(l!=null)StopScopeFx(l.Ids);},"#285E63");DockPanel.SetDock(release,Dock.Right);row.Children.Add(release);
            var pick=Ui.Btn(EffectMeta(current.Preset).Title+" · "+current.Ids.Length,()=>EditLiveLayer(clockRef),ReferenceEquals(deckEditClock,clockRef)?"#5340A6":"#29384C");pick.ToolTip=string.Join(", ",show.Fixtures.Where(f=>current.Ids.Contains(f.Id)).Select(f=>f.Name));pick.HorizontalContentAlignment=HorizontalAlignment.Left;row.Children.Add(pick);deckLayersPanel.Children.Add(row);
        }
        if(deckEditClock!=null&&!fxLayers.Any(x=>ReferenceEquals(x.PhaseClock,deckEditClock)))deckEditClock=null;
        var active=fxLayers.FirstOrDefault(x=>ReferenceEquals(x.PhaseClock,deckEditClock));
        deckEditStatus.Text=active==null?"Seleziona un preset o un livello attivo":"MODIFICA LIVE · "+EffectMeta(active.Preset).Title+" · "+active.Ids.Length+" unità";
    }
    void EditLiveLayer(LiveEffectClock clockRef){
        var l=fxLayers.FirstOrDefault(x=>ReferenceEquals(x.PhaseClock,clockRef));if(l==null||blackout)return;
        loadingDeck=true;try{deckEditClock=clockRef;chosenPreset=l.Preset;deckTempo.Value=l.Bpm;deckLevel.Value=l.Level;deckMotion.IsChecked=l.Motion;syncLiveFx.IsChecked=l.Sync;deckCustom.IsChecked=l.Colors.Length>0;if(l.Colors.Length>0){deckColorA.Text=l.Colors[0];deckColorB.Text=l.Colors.Length>1?l.Colors[1]:l.Colors[0];}}finally{loadingDeck=false;}
        UpdateDeckActive();
    }
    void UpdateDeckActive(){RefreshDeckLayers();deckActive.Text=fxLayers.Count>0||liveSceneStates.Count>0?string.Join("  |  ",fxLayers.Select(l=>$"{EffectMeta(l.Preset).Title} · {l.Ids.Length}").Concat(liveSceneStates.Count>0?new[]{$"LOOK · {liveSceneStates.Count}"}:Array.Empty<string>())):$"PRONTO / {EffectMeta(chosenPreset).Title}";foreach(var tile in effectTiles)tile.Value.Background=Ui.B(fxLayers.Any(l=>l.Preset==tile.Key)?"#5340A6":chosenPreset==tile.Key?"#354367":"#202C40");}
    int[] ScopeIds()=>ResolveScope(deckScope.SelectedIndex);
    int[] ResolveScope(int index)=>index switch{1=>show.Fixtures.Select(f=>f.Id).ToArray(),2=>show.Fixtures.Where(f=>!f.Moving).Select(f=>f.Id).ToArray(),3=>show.Fixtures.Where(f=>f.Moving).Select(f=>f.Id).ToArray(),4 or 5 or 6=>show.Fixtures.Where(f=>RigGroups.Bank(f)==index-4).Select(f=>f.Id).ToArray(),>=7 when index-7<show.Groups.Count=>show.Groups[index-7].Ids.ToArray(),0=>selected.ToArray(),_=>Array.Empty<int>()};
    bool ReadDeckColors(out string[] colors){colors=[];if(deckCustom.IsChecked!=true)return true;var a=deckColorA.Text.Trim();var b=deckColorB.Text.Trim();if(!EffectFavorite.ValidColor(a)||!EffectFavorite.ValidColor(b)){MessageBox.Show("Usa due colori nel formato #RRGGBB.");return false;}colors=[a.ToUpperInvariant(),b.ToUpperInvariant()];return true;}
    void StartDeckEffect(){if(blackout||!ReadDeckColors(out var colors))return;var ids=ScopeIds();if(ids.Length==0){deckActive.Text="Destinazione vuota · assegna le luci in Gruppi e ruoli";return;}var layer=StartEffect(chosenPreset,ids,(int)deckTempo.Value,(int)deckLevel.Value,deckMotion.IsChecked==true,colors,parallelFx.IsChecked==true,syncLiveFx.IsChecked==true);if(layer!=null){deckEditClock=layer.PhaseClock;UpdateDeckActive();}}
    void RefreshFavorites(){show.Favorites??=[];show.Favorites.RemoveAll(f=>f==null||!f.IsValid());favoriteList.ItemsSource=null;favoriteList.ItemsSource=show.Favorites;}
    void SaveFavorite(){if(!ReadDeckColors(out var colors))return;var name=favoriteName.Text.Trim();var entry=new EffectFavorite{Name=name,Preset=chosenPreset,Bpm=(int)deckTempo.Value,Level=(int)deckLevel.Value,Motion=deckMotion.IsChecked==true,Scope=deckScope.SelectedIndex>=7?0:deckScope.SelectedIndex,SelectedIds=ScopeIds(),Colors=colors};if(!entry.IsValid()||entry.SelectedIds.Length==0){MessageBox.Show("Imposta un nome (max 40 caratteri) e una destinazione valida.");return;}if(show.Favorites.Any(f=>f.Name.Equals(name,StringComparison.OrdinalIgnoreCase))){MessageBox.Show("Nome già utilizzato. Scegline un altro o elimina il precedente.");return;}show.Favorites.Add(entry);if(!SaveNow()){show.Favorites.Remove(entry);return;}RefreshFavorites();favoriteList.SelectedItem=entry;favoriteName.Clear();}
    void LoadFavorite(){if(favoriteList.SelectedItem is not EffectFavorite f)return;loadingDeck=true;try{chosenPreset=f.Preset;deckTempo.Value=f.Bpm;deckLevel.Value=f.Level;deckScope.SelectedIndex=f.Scope;if(f.Scope==0){selected.Clear();foreach(int id in f.SelectedIds.Where(id=>show.Fixtures.Any(x=>x.Id==id)))selected.Add(id);if(selected.Count==0)selected.Add(show.Fixtures[0].Id);Refresh();}deckCustom.IsChecked=f.Colors.Length==2;if(f.Colors.Length==2){deckColorA.Text=f.Colors[0];deckColorB.Text=f.Colors[1];}deckMotion.IsChecked=f.Motion;UpdateDeckActive();}finally{loadingDeck=false;}}
    void DeleteFavorite(){if(favoriteList.SelectedItem is not EffectFavorite f)return;int index=show.Favorites.IndexOf(f);var keys=show.Shortcuts.Where(x=>x.Kind==ShortcutKind.Favorite&&x.Target==f.Name).ToList();show.Shortcuts.RemoveAll(x=>keys.Contains(x));show.Favorites.RemoveAt(index);if(!SaveNow()){show.Favorites.Insert(index,f);show.Shortcuts.AddRange(keys);}RefreshFavorites();}
    UIElement BuildPatchPage(){var body=Ui.Stack(Ui.T("DMX / PATCH",19,"#F1EEFF",true),Ui.T("Universe 1 · 512 canali. Applica tutti gli indirizzi insieme. Il salvataggio è immediato e resta valido dopo aggiornamenti e riavvii.",12,"#AABBD4"));foreach(var f in show.Fixtures){var row=new Grid{Margin=new(0,5,0,2)};row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=new(80)});Ui.At(row,Ui.Stack(Ui.T(f.Name,13,"#F1F4FF",true),Ui.T($"{DmxUniverse.Width(f)} CH",11,"#9AAAC4")),0);var box=Ui.Box(f.Address.ToString());patchBoxes[f.Id]=box;Ui.At(row,box,0,1);body.Children.Add(row);}body.Children.Add(Ui.Btn("Applica e salva patch",()=>{var changes=new Dictionary<int,int>();foreach(var item in patchBoxes){if(!int.TryParse(item.Value.Text,out int n)){MessageBox.Show("Inserisci indirizzi numerici.");return;}changes[item.Key]=n;}CommitAddresses(changes);},"#5340A6"));body.Children.Add(Ui.Btn("Ricarica valori salvati",SyncPatchBoxes));body.Children.Add(Ui.T("Disconnetti l'uscita DMX prima di cambiare indirizzi. Il software non riprogramma il display delle luci.",11,"#F1BD7A"));return Scroll(body);}
    void SyncPatchBoxes(){foreach(var f in show.Fixtures)if(patchBoxes.TryGetValue(f.Id,out var b))b.Text=f.Address.ToString();}
    void CommitAddresses(Dictionary<int,int> changes){if(output!=null){MessageBox.Show("Disarma DMX prima di cambiare indirizzi.");return;}try{AddressPatch.Validate(show.Fixtures,changes);}catch(Exception e){MessageBox.Show(e.Message,"Patch DMX");return;}var old=show.Fixtures.ToDictionary(f=>f.Id,f=>f.Address);ambientActive=false;idleBase.Clear();StopPreset();auto=false;foreach(var f in show.Fixtures)if(changes.TryGetValue(f.Id,out int n))f.Address=n;if(!SaveNow()){foreach(var f in show.Fixtures)f.Address=old[f.Id];SyncPatchBoxes();Refresh();return;}SyncPatchBoxes();Refresh();}
}
