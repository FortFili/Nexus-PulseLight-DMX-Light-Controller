using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly ComboBox shortcutKey=new(){ItemsSource="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Select(c=>c.ToString()).ToArray(),SelectedIndex=0};
    readonly ComboBox shortcutTarget=new(){DisplayMemberPath="Label"};
    readonly StackPanel shortcutRows=new();
    readonly ComboBox shortcutScope=Choose("Selezione corrente","Tutti i dispositivi","Solo PAR","Solo teste","Gruppo A","Gruppo B","Gruppo C");
    int[] shortcutStoredIds=[];
    const string SavedShortcutScope="Mantieni luci memorizzate";
    readonly Slider keyBpm=new(){Minimum=30,Maximum=180,Value=90,TickFrequency=1,IsSnapToTickEnabled=true};
    readonly Slider keyLevel=new(){Minimum=0,Maximum=100,Value=45,TickFrequency=1,IsSnapToTickEnabled=true};
    readonly CheckBox keyMotion=Toggle("Consenti movimento teste (richiede armo)",false),keyCustom=Toggle("Due colori personalizzati",false),keyParallel=Toggle("Mantieni gli altri FX live",true),keySync=Toggle("Sincronizza con beat Pulse Music",true);
    readonly TextBox keyColorA=Ui.Box("#FF4000"),keyColorB=Ui.Box("#7040FF");
    readonly CheckBox bindFixed=Toggle("Memorizza destinazione e parametri del tasto",true);
    readonly CheckBox keyStrobeHold=Toggle("Strobo: solo mentre tengo premuto",true);
    readonly ComboBox keyStrobeColor=new(){ItemsSource=Enum.GetValues<StrobeColor>(),SelectedItem=StrobeColor.Scene};
    readonly ComboBox keyStrobeSeconds=new(){ItemsSource=new double[]{.5,1,2,4},SelectedItem=1.0};
    readonly TextBlock shortcutStatus=Ui.T("TASTI / PRONTO",12,"#F8BB6B",true);
    record ShortcutChoice(string Label,Scene? Scene,FxShortcut? Effect);
    UIElement BuildShortcutPage(){
        var root=Ui.Stack(Ui.T("TASTIERA / PERFORMANCE",19,"#F1EEFF",true),Ui.T("Associa un tasto a DMX o NEXUS, senza duplicazioni; un tasto può eseguire fino a 8 azioni contemporanee (DMX + ESP). ESC resta blackout. Le scorciatoie sono attive in tutte le sezioni della finestra principale, tranne durante la scrittura o con un menu a tendina aperto.",12,"#AABBD4"));
        root.Children.Add(Ui.Card(Ui.Stack(Ui.T("01 / TASTO E AZIONE",12,"#A99AFB",true),Ui.T("Tasto",12),shortcutKey,Ui.T("Destinazione",12),shortcutTarget)));
        var tempo=Ui.T($"Tempo: {keyBpm.Value:0} BPM",12);var level=Ui.T($"Intensità: {keyLevel.Value:0}%",12);keyBpm.ValueChanged+=(_,_)=>tempo.Text=$"Tempo: {keyBpm.Value:0} BPM";keyLevel.ValueChanged+=(_,_)=>level.Text=$"Intensità: {keyLevel.Value:0}%";
        var colorRow=new UniformGrid{Columns=2};colorRow.Children.Add(keyColorA);colorRow.Children.Add(keyColorB);
        var presetCard=Ui.Card(Ui.Stack(Ui.T("02 / PRESET DMX",12,"#A99AFB",true),bindFixed,Ui.T("Luci da associare",12),shortcutScope,tempo,keyBpm,level,keyLevel,keyParallel,keySync,keyMotion,keyCustom,colorRow,Ui.Btn("Importa parametri dal banco FX",()=>{CopyBankToShortcut();},"#38516C"),Ui.T("I gruppi vengono salvati come elenco di luci. Se disattivi il preset fisso, il tasto usa le impostazioni del banco live corrente. Scene e preferiti richiamano i propri dati.",11,"#AABBD4")));
        root.Children.Add(presetCard);
        var strobeCard=Ui.Card(Ui.Stack(Ui.T("STROBO DMX / PARAMETRI DEL TASTO",12,"#F8BB6B",true),keyStrobeHold,Ui.T("Colore strobo",12),keyStrobeColor,Ui.T("Durata massima (s)",12),keyStrobeSeconds,Ui.T("Usa la destinazione e intensita del pannello sopra. I limiti globali e l armo restano validi. La prova con mouse e temporizzata.",11,"#AABBD4"),shortcutStatus));
        root.Children.Add(strobeCard);
        var nexusKeyHelp=Ui.T("TASTI NEXUS · CH1–CH6, cassoni e MOBILE attivi mentre sono premuti; FLASH si arresta al rilascio o dopo 4 s. Per gli FX NEXUS usa 08 · ESP Effetti; le impostazioni hardware restano in Impostazioni. I relè devono essere online e armati; la regia AUTO rimane disponibile.",12,"#7FE7CA");
        nexusKeyHelp.TextWrapping=TextWrapping.Wrap;root.Children.Add(nexusKeyHelp);
        void UpdateShortcutPanels(){
            var kind=(shortcutTarget.SelectedItem as ShortcutChoice)?.Effect?.Kind;
            bool nexus=kind==ShortcutKind.Nexus;
            presetCard.Visibility=nexus?Visibility.Collapsed:Visibility.Visible;
            strobeCard.Visibility=kind==ShortcutKind.Strobe?Visibility.Visible:Visibility.Collapsed;
            nexusKeyHelp.Visibility=nexus?Visibility.Visible:Visibility.Collapsed;
        }
        shortcutTarget.SelectionChanged+=(_,_)=>UpdateShortcutPanels();
        UpdateShortcutPanels();
        shortcutKey.SelectionChanged+=(_,_)=>LoadShortcutEditor();
        var editActions=new UniformGrid{Columns=2};
        void SaveKey(bool append){
            if(shortcutKey.SelectedItem is not string key||shortcutTarget.SelectedItem is not ShortcutChoice choice)return;
            if(!append&&(show.Scenes.Any(s=>s.Key==key)||show.Shortcuts.Any(s=>s.Key==key))
                &&MessageBox.Show(this,$"Sostituire tutte le azioni del tasto {key}?","Tastiera",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var old=show.Scenes.Select(s=>(Scene:s,Key:s.Key)).ToArray();var fx=show.Shortcuts.ToList();
            try{
                var binding=ConfiguredKeyAction(key,choice);
                if(choice.Scene==null&&binding==null)return;
                if(append)ShortcutMap.Append(show,key,choice.Scene,binding);
                else ShortcutMap.Assign(show,key,choice.Scene,binding);
                if(!SaveNow()){foreach(var x in old)x.Scene.Key=x.Key;show.Shortcuts=fx;return;}
                shortcutStatus.Text=$"[{key}] azioni salvate";
            }catch(Exception e){foreach(var x in old)x.Scene.Key=x.Key;show.Shortcuts=fx;MessageBox.Show(this,e.Message,"Tastiera");}
            RefreshShortcuts();LoadShortcutEditor();RenderScenes();
        }
        editActions.Children.Add(Ui.Btn("Sostituisci tutto",()=>SaveKey(false),"#38516C"));
        editActions.Children.Add(Ui.Btn("+ Aggiungi al tasto",()=>SaveKey(true),"#285E63"));
        root.Children.Add(editActions);
        root.Children.Add(Ui.T("Le azioni sono eseguite nell'ordine indicato. Solo gli strobo configurati come momentanei si fermano al rilascio; le altre azioni seguono la loro durata e i limiti hardware. Fino a 8 azioni per tasto.",11,"#AABBD4"));
        root.Children.Add(Ui.T("03 / MAPPATURA ATTIVA · usa la tastiera per provare le azioni momentanee",13,"#B7A7FF",true));root.Children.Add(shortcutRows);return Scroll(root);
    }
    FxShortcut? ConfiguredKeyAction(string key,ShortcutChoice choice){
        if(choice.Effect==null)return null;
        var binding=new FxShortcut{Kind=choice.Effect.Kind,Target=choice.Effect.Target,
            Parallel=keyParallel.IsChecked==true,SyncMusic=keySync.IsChecked==true};
        if(binding.Kind==ShortcutKind.Preset&&bindFixed.IsChecked==true){
            string[] colors=keyCustom.IsChecked==true?[keyColorA.Text.Trim().ToUpperInvariant(),keyColorB.Text.Trim().ToUpperInvariant()]:[];
            if(colors.Any(c=>!EffectFavorite.ValidColor(c)))throw new ArgumentException("Usa colori #RRGGBB");
            var ids=shortcutScope.SelectedItem?.ToString()==SavedShortcutScope?shortcutStoredIds:ResolveScope(shortcutScope.SelectedIndex);
            binding.PresetSettings=new EffectFavorite{Name="Tasto "+key,Preset=Enum.Parse<Preset>(binding.Target),Scope=0,
                SelectedIds=ids.Distinct().ToArray(),Bpm=(int)keyBpm.Value,Level=(int)keyLevel.Value,
                Motion=keyMotion.IsChecked==true,Colors=colors};
        }
        if(binding.Kind==ShortcutKind.LiveControl&&binding.Target=="StopScope"&&bindFixed.IsChecked==true)
            binding.StopIds=(shortcutScope.SelectedItem?.ToString()==SavedShortcutScope?shortcutStoredIds:ResolveScope(shortcutScope.SelectedIndex)).Distinct().ToArray();
        if(binding.Kind==ShortcutKind.Strobe&&binding.Target=="Manual"&&bindFixed.IsChecked==true){
            var ids=shortcutScope.SelectedItem?.ToString()==SavedShortcutScope?shortcutStoredIds:ResolveScope(shortcutScope.SelectedIndex);
            binding.StrobeSettings=new StrobeKeySettings{Ids=ids.Distinct().ToArray(),Level=(int)keyLevel.Value,
                Color=(StrobeColor)(keyStrobeColor.SelectedItem??StrobeColor.Scene),
                Seconds=(double)(keyStrobeSeconds.SelectedItem??1.0),Hold=keyStrobeHold.IsChecked==true};
        }
        return binding;
    }
    void FillShortcutScopes(string? selection){
        var scopes=new[]{"Selezione corrente","Tutti i dispositivi","Solo PAR","Solo teste","Gruppo A","Gruppo B","Gruppo C"}.Concat(show.Groups.Select(g=>"★ "+g.Name)).ToList();
        if(shortcutStoredIds.Length>0)scopes.Add(SavedShortcutScope);shortcutScope.ItemsSource=scopes;shortcutScope.SelectedIndex=Math.Max(0,scopes.IndexOf(selection??"Selezione corrente"));
    }
    void CopyBankToShortcut(){
        keyBpm.Value=deckTempo.Value;keyLevel.Value=deckLevel.Value;keyMotion.IsChecked=deckMotion.IsChecked;keyCustom.IsChecked=deckCustom.IsChecked;keyColorA.Text=deckColorA.Text;keyColorB.Text=deckColorB.Text;keyParallel.IsChecked=parallelFx.IsChecked;keySync.IsChecked=syncLiveFx.IsChecked;
        shortcutStoredIds=ScopeIds();FillShortcutScopes(SavedShortcutScope);
    }
    void LoadShortcutEditor(){
        if(shortcutKey.SelectedItem is not string key)return;
        var scene=show.Scenes.FirstOrDefault(x=>x.Key==key);var binding=show.Shortcuts.FirstOrDefault(x=>x.Key==key);
        if(binding?.Kind==ShortcutKind.Composite){
            var first=binding.Actions.FirstOrDefault();
            if(first?.Kind==ShortcutKind.Scene)scene=show.Scenes.FirstOrDefault(x=>x.Id==first.Target);
            binding=first?.Kind==ShortcutKind.Scene?null:first;
        }
        if(scene!=null||binding!=null){var choices=shortcutTarget.ItemsSource as IEnumerable<ShortcutChoice>;var choice=choices?.FirstOrDefault(c=>scene!=null?c.Scene==scene:c.Effect?.Kind==binding!.Kind&&c.Effect?.Target==binding.Target);if(choice!=null)shortcutTarget.SelectedItem=choice;}else shortcutTarget.SelectedIndex=-1;
        shortcutStoredIds=[];bindFixed.IsChecked=binding==null||binding.PresetSettings!=null||binding.StopIds!=null||binding.StrobeSettings!=null;
        keyStrobeHold.IsChecked=true;keyStrobeColor.SelectedItem=show.Music.StrobeColor;keyStrobeSeconds.SelectedItem=show.Music.ManualStrobeSeconds;
        if(binding?.PresetSettings is EffectFavorite fx){
            shortcutStoredIds=fx.SelectedIds.ToArray();keyBpm.Value=fx.Bpm;keyLevel.Value=fx.Level;keyMotion.IsChecked=fx.Motion;keyCustom.IsChecked=fx.Colors.Length==2;if(fx.Colors.Length==2){keyColorA.Text=fx.Colors[0];keyColorB.Text=fx.Colors[1];}keyParallel.IsChecked=binding.Parallel;keySync.IsChecked=binding.SyncMusic;FillShortcutScopes(SavedShortcutScope);
        }else if(binding?.StrobeSettings is StrobeKeySettings sk){shortcutStoredIds=sk.Ids.ToArray();keyLevel.Value=sk.Level;keyStrobeHold.IsChecked=sk.Hold;keyStrobeColor.SelectedItem=sk.Color;keyStrobeSeconds.SelectedItem=sk.Seconds;FillShortcutScopes(SavedShortcutScope);}
        else if(binding?.StopIds is int[] fixedIds){shortcutStoredIds=fixedIds.ToArray();FillShortcutScopes(SavedShortcutScope);}
        else{FillShortcutScopes("Selezione corrente");if(binding==null){keyBpm.Value=deckTempo.Value;keyLevel.Value=deckLevel.Value;keyMotion.IsChecked=false;keyCustom.IsChecked=deckCustom.IsChecked;keyColorA.Text=deckColorA.Text;keyColorB.Text=deckColorB.Text;keyParallel.IsChecked=true;keySync.IsChecked=true;}}
    }
    void RefreshShortcuts(){
        FillShortcutScopes(shortcutScope.SelectedItem?.ToString());
        string? priorLabel=(shortcutTarget.SelectedItem as ShortcutChoice)?.Label;var choices=new List<ShortcutChoice>();choices.AddRange(show.Scenes.Select(s=>new ShortcutChoice("SCENA · "+s.Name,s,null)));
        choices.AddRange(Enum.GetValues<Preset>().Select(p=>new ShortcutChoice("FX · "+EffectMeta(p).Title,null,new(){Kind=ShortcutKind.Preset,Target=p.ToString()})));
        choices.AddRange(show.Favorites.Select(f=>new ShortcutChoice("MIO FX · "+f.Name,null,new(){Kind=ShortcutKind.Favorite,Target=f.Name})));
        foreach(var (action,label) in new[]{
            ("C1","ESP CUCINA · CH1 premuto"),("C2","ESP CUCINA · CH2 premuto"),
            ("C3","ESP CUCINA · CH3 premuto"),("C4","ESP CUCINA · CH4 premuto"),
            ("C5","ESP CUCINA · CH5 premuto"),("C6","ESP CUCINA · CH6 premuto"),
            ("G1","ESP · cassone 1"),("G2","ESP · cassone 2"),
            ("G3","ESP · cassone 3"),("M1","ESP MOBILE · gruppo 4 luci"),
            ("ALL","ESP · tutte mentre tieni premuto"),
            ("ALL_FIXED","ESP · tutte fisse ON / OFF"),
            ("FLASH","ESP · strobo mentre tieni premuto"),
            ("DMX_FLASH","STROBO DMX · mentre premuto"),
            ("DMX_PULSE","STROBO DMX · impulso"),
            ("DMX_PAR","STROBO DMX · impulso PAR"),
            ("DMX_HEADS","STROBO DMX · impulso teste confermate"),
            ("DMX_RELEASE","STROBO DMX · ferma impulso manuale"),
            ("DUAL_FLASH","STROBO · DMX + ESP (tasto unico)"),
            ("STOP","ESP · ferma effetti e uscite manuali")})
            choices.Add(new("NEXUS · "+label,null,new(){Kind=ShortcutKind.Nexus,Target=action}));
        foreach(var fx in Enum.GetValues<NexusPattern>().Where(x=>x!=NexusPattern.Automatic))
            choices.Add(new("NEXUS · effetto "+fx,null,new(){Kind=ShortcutKind.Nexus,Target="FX:"+fx}));
        choices.Add(new("LIVE · restituisci tutto alla regia",null,new(){Kind=ShortcutKind.LiveControl,Target="ReturnAuto"}));choices.Add(new("LIVE · restituisci destinazione alla regia",null,new(){Kind=ShortcutKind.LiveControl,Target="StopScope"}));
        choices.Add(new("STROBO · avvia comando armato",null,new(){Kind=ShortcutKind.Strobe,Target="Manual"}));choices.Add(new("STROBO · STOP e disarma",null,new(){Kind=ShortcutKind.Strobe,Target="Stop"}));
        foreach(var m in Enum.GetValues<LaserPreviewMode>().Where(m=>ShortcutMap.TargetExists(show,new FxShortcut{Kind=ShortcutKind.LaserPreview,Target=m.ToString()})))choices.Add(new("LASER VIRTUALE · "+m,null,new(){Kind=ShortcutKind.LaserPreview,Target=m.ToString()}));
        shortcutTarget.ItemsSource=choices;shortcutTarget.SelectedItem=choices.FirstOrDefault(c=>c.Label==priorLabel)??choices.FirstOrDefault();shortcutRows.Children.Clear();
        string ActionLabel(FxShortcut action)=>action.Kind==ShortcutKind.Scene
            ?"SCENA · "+(show.Scenes.FirstOrDefault(s=>s.Id==action.Target)?.Name??"Non trovata")
            :action.Kind+" · "+action.Target;
        var entries=show.Scenes.Where(s=>s.Key!="").Select(s=>(s.Key,Label:"SCENA · "+s.Name))
            .Concat(show.Shortcuts.Select(s=>(s.Key,Label:s.Kind==ShortcutKind.Composite
                ?string.Join("  +  ",s.Actions.Select(ActionLabel))
                :ActionLabel(s)))).OrderBy(x=>x.Key);
        foreach(var entry in entries){
            var row=new Grid{Margin=new(0,3,0,3)};row.ColumnDefinitions.Add(new(){Width=new(48)});
            row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new(){Width=new(78)});
            Ui.At(row,Ui.Btn(entry.Key,()=>DispatchShortcut(entry.Key),"#38516C"),0);
            Ui.At(row,Ui.T(entry.Label,12),0,1);
            Ui.At(row,Ui.Btn("Rimuovi",()=>{
                var old=show.Scenes.Select(s=>(Scene:s,Key:s.Key)).ToArray();var fx=show.Shortcuts.ToList();
                ShortcutMap.Remove(show,entry.Key);
                if(!SaveNow()){foreach(var x in old)x.Scene.Key=x.Key;show.Shortcuts=fx;}
                RefreshShortcuts();RenderScenes();
            }),0,2);shortcutRows.Children.Add(row);
            var composite=show.Shortcuts.FirstOrDefault(x=>x.Key==entry.Key&&x.Kind==ShortcutKind.Composite);
            if(composite==null)continue;
            for(int i=0;i<composite.Actions.Count;i++){
                int index=i;
                var action=composite.Actions[index];
                var sub=new DockPanel{Margin=new Thickness(65,0,0,4)};
                var removeOne=Ui.Btn("−",()=>{
                    var original=show.Shortcuts.ToList();
                    var copy=composite.Actions.Where((_,j)=>j!=index).ToList();
                    show.Shortcuts.Remove(composite);
                    if(copy.Count==1){
                        var one=copy[0];one.Key=entry.Key;
                        if(one.Kind==ShortcutKind.Scene){var scene=show.Scenes.FirstOrDefault(x=>x.Id==one.Target);if(scene!=null)scene.Key=entry.Key;}
                        else show.Shortcuts.Add(one);
                    }else if(copy.Count>1)show.Shortcuts.Add(new FxShortcut{Key=entry.Key,Kind=ShortcutKind.Composite,Actions=copy});
                    if(!SaveNow()){show.Shortcuts=original;var scene=show.Scenes.FirstOrDefault(x=>x.Key==entry.Key);if(scene!=null)scene.Key="";}
                    RefreshShortcuts();RenderScenes();
                },"#493A4A");
                DockPanel.SetDock(removeOne,Dock.Right);sub.Children.Add(removeOne);
                sub.Children.Add(Ui.T($"{index+1}. {ActionLabel(action)}",11,"#AFC4D8"));
                shortcutRows.Children.Add(sub);
            }
        }
    }
    void RecallScene(Scene s){ApplyNexusScene(s);if(ambientActive&&!blackout){RecallLiveLook(s);TickAmbient();return;}if(auto){if(!blackout)RecallLiveLook(s);return;}ExitAutoForManual();idleBase.Clear();StopManualStrobe();StopPreset();auto=false;show.Apply(s);RestoreVisualPreview(s.VisualPreview);Refresh();}
    bool DispatchShortcut(string key,bool fromKeyboard=false){
        if(!ShortcutMap.ValidKey(key))return false;
        var scene=show.Scenes.FirstOrDefault(x=>x.Key==key);
        var binding=show.Shortcuts.FirstOrDefault(x=>x.Key==key);
        if(scene==null&&binding==null)return false;
        if(blackout){ShortcutNotice("BLACKOUT ATTIVO / ripristina prima di usare i tasti");return true;}
        if(scene!=null){RecallScene(scene);return true;}
        if(binding!.Kind==ShortcutKind.Composite){
            // Un tasto puo' avere piu' azioni, ma il bus DMX possiede un solo
            // comando shutter manuale alla volta. Non lanciarlo due volte nella
            // stessa pressione (Strobe + DMX_FLASH / DUAL_FLASH).
            bool dmxStrobeSent=false;
            foreach(var action in binding.Actions.OrderBy(ShortcutMap.StartsShutter).ToArray()){
                bool dmxStrobe=ShortcutMap.StartsShutter(action);
                if(dmxStrobe&&dmxStrobeSent){
                    // DUAL_FLASH deve conservare il proprio comando ESP anche
                    // quando il DMX e' gia' stato richiesto dal tasto.
                    if(action.Kind==ShortcutKind.Nexus&&action.Target=="DUAL_FLASH")
                        DispatchNexusKey(key,action.Target,fromKeyboard,skipDmxFlash:true);
                    continue;
                }
                DispatchShortcutAction(key,action,fromKeyboard);
                if(dmxStrobe)dmxStrobeSent=true;
            }
            return true;
        }
        DispatchShortcutAction(key,binding,fromKeyboard);
        return true;
    }
    void DispatchShortcutAction(string key,FxShortcut binding,bool fromKeyboard){
        if(binding.Kind==ShortcutKind.Scene){
            var s=show.Scenes.FirstOrDefault(x=>x.Id==binding.Target);
            if(s!=null)RecallScene(s);return;
        }
        if(binding.Kind==ShortcutKind.Nexus){DispatchNexusKey(key,binding.Target,fromKeyboard);return;}
        if(binding.Kind==ShortcutKind.Favorite){
            var favorite=show.Favorites.FirstOrDefault(x=>x.Name==binding.Target);
            if(favorite==null)return;favoriteList.SelectedItem=favorite;LoadFavorite();StartDeckEffect();
        }
        else if(binding.Kind==ShortcutKind.Strobe){
            if(binding.Target=="Stop"){DisarmStrobe();Push();}
            else {var cfg=binding.StrobeSettings;
                StartManualStrobe(cfg?.Ids??DefaultStrobeKeyIds(),cfg,fromKeyboard&&cfg?.Hold==true?key:null);}
        }
        else if(binding.Kind==ShortcutKind.LaserPreview){
            if(Enum.TryParse<LaserPreviewMode>(binding.Target,out var mode))SetLaserPreview(mode);
        }
        else if(binding.Kind==ShortcutKind.LiveControl){
            if(binding.Target=="ReturnAuto")ReturnLiveToAuto();else StopScopeFx(binding.StopIds??ScopeIds());
        }
        else if(Enum.TryParse<Preset>(binding.Target,out var preset)){
            chosenPreset=preset;
            if(binding.PresetSettings is EffectFavorite fx)
                StartEffect(preset,fx.SelectedIds,fx.Bpm,fx.Level,fx.Motion,fx.Colors,binding.Parallel,binding.SyncMusic);
            else StartDeckEffect();
        }
    }
    UIElement BuildTransitionPanel(){
        var cfg=show.Music;var mode=new ComboBox{ItemsSource=new[]{"Mantieni ultimo look","Living / atmosfera","Scena salvata"},SelectedIndex=(int)cfg.Transition};
        mode.SelectionChanged+=(_,_)=>{if(mode.SelectedIndex>=0)cfg.Transition=(TransitionMode)mode.SelectedIndex;};
        var scenes=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="Id"};musicSceneChoices.Add((scenes,()=>cfg.TransitionScene,v=>cfg.TransitionScene=v));scenes.SelectionChanged+=(_,_)=>{if(!syncingScenes&&scenes.SelectedValue is string id)cfg.TransitionScene=id;};
        var lev=new Slider{Minimum=0,Maximum=100,Value=cfg.TransitionLevel,TickFrequency=1,IsSnapToTickEnabled=true};var levLabel=Ui.T($"Livello living: {cfg.TransitionLevel}% del master",12);lev.ValueChanged+=(_,_)=>{cfg.TransitionLevel=(int)lev.Value;levLabel.Text=$"Livello living: {cfg.TransitionLevel}% del master";};
        var fade=new Slider{Minimum=0,Maximum=2000,Value=cfg.TransitionMs,TickFrequency=50,IsSnapToTickEnabled=true};var fadeLabel=Ui.T($"Dissolvenza nuovo brano: {cfg.TransitionMs} ms",12);fade.ValueChanged+=(_,_)=>{cfg.TransitionMs=(int)fade.Value;fadeLabel.Text=$"Dissolvenza nuovo brano: {cfg.TransitionMs} ms";};
        var smooth=new Slider{Minimum=0,Maximum=100,Value=cfg.FadePercent,TickFrequency=5,IsSnapToTickEnabled=true};var smoothLabel=Ui.T($"Morbidezza dissolvenze: {cfg.FadePercent}% (ricomponi)",12);smooth.ValueChanged+=(_,_)=>{cfg.FadePercent=(int)smooth.Value;smoothLabel.Text=$"Morbidezza dissolvenze: {cfg.FadePercent}% (ricomponi)";};
        var pace=new Slider{Minimum=50,Maximum=200,Value=cfg.MotionPace,TickFrequency=10,IsSnapToTickEnabled=true};var paceLabel=Ui.T($"Ritmo traiettorie: {cfg.MotionPace}% (ricomponi)",12);pace.ValueChanged+=(_,_)=>{cfg.MotionPace=(int)pace.Value;paceLabel.Text=$"Ritmo traiettorie: {cfg.MotionPace}% (ricomponi)";};
        var effectPace=new Slider{Minimum=50,Maximum=300,Value=cfg.EffectPace,TickFrequency=10,IsSnapToTickEnabled=true};var effectPaceLabel=Ui.T($"Velocità effetti luce: {cfg.EffectPace}% (live immediato, ricomponi per la partitura)",12);effectPace.ValueChanged+=(_,_)=>{cfg.EffectPace=(int)effectPace.Value;effectPaceLabel.Text=$"Velocità effetti luce: {cfg.EffectPace}% (live immediato, ricomponi per la partitura)";};
        var velocity=new Slider{Minimum=0,Maximum=100,Value=cfg.MotionVelocity,TickFrequency=1,IsSnapToTickEnabled=true};var velocityLabel=Ui.T($"Velocità motore teste: {cfg.MotionVelocity}% (ricomponi)",12);velocity.ValueChanged+=(_,_)=>{cfg.MotionVelocity=(int)velocity.Value;velocityLabel.Text=$"Velocità motore teste: {cfg.MotionVelocity}% (ricomponi)";};
        return Ui.Card(Ui.Stack(Ui.T("TRANSIZIONI / CONTINUITÀ",15,"#B7A7FF",true),Ui.T("Cambio brano, pausa, analisi e STOP ordinario mantengono un fondo LED. La perdita del clock disattiva gli FX fisici e lascia solo il fondo LED; ESC e guasto DMX restano blackout.",11,"#AABBD4"),mode,scenes,levLabel,lev,fadeLabel,fade,smoothLabel,smooth,paceLabel,pace,effectPaceLabel,effectPace,velocityLabel,velocity,Ui.Btn("Ritmo e velocità consigliati",()=>{pace.Value=150;velocity.Value=65;effectPace.Value=200;},"#38516C"),Ui.Btn("Salva transizioni",Save)),"#192336");
    }
    readonly StackPanel orientationRows=new();
    UIElement BuildOrientationPage()=>Scroll(Ui.Stack(Ui.T("PALCO / ORIENTAMENTO",19,"#F1EEFF",true),Ui.T("Allinea il disegno al montaggio reale, imposta centri e ampiezza della coreografia e limita ogni asse separatamente. I limiti sono applicati ai comandi e alla simulazione.",12,"#AABBD4"),orientationRows,Ui.Btn("Allinea il layout alla griglia",()=>{foreach(var f in show.Fixtures){f.X=Math.Round(f.X*20)/20;f.Y=Math.Round(f.Y*20)/20;}RenderStage();Save();},"#38516C")));
    void RefreshOrientation(){orientationRows.Children.Clear();foreach(var f in show.Fixtures.Where(f=>f.Moving)){var d=PreviewGeometry.Direction(f);orientationRows.Children.Add(Ui.Card(Ui.Stack(Ui.T(f.Name,15,"#F1EEFF",true),Ui.T($"Offset azimut {f.PreviewYaw:0}° · elevazione {f.PreviewPitch:0}°",12),Ui.T($"Direzione comandata {d.Yaw:0}° / {d.Elevation:0}°",12,"#AABBD4"),Ui.Btn("Calibra direzione",()=>{CalibratePreview(f);RefreshOrientation();},"#38516C"),Ui.T($"Centro show: pan {f.ShowPanCenter}% / tilt {f.ShowTiltCenter}% · ampiezza {f.ShowMotionGain}%",12),Ui.Btn("Centro e ampiezza dei movimenti",()=>EditMotionCenter(f),"#38516C"),Ui.T($"Limiti pan {f.PanMin}–{f.PanMax}% · tilt {f.TiltMin}–{f.TiltMax}%",12,"#7CDBB8",true),Ui.Btn("Limiti movimento / prova virtuale",()=>EditMotionBounds(f),"#235B50"))));}}
    void EditMotionCenter(Fixture f){
        if(auto){MessageBox.Show("Ferma lo show prima di modificare il centro delle traiettorie.");return;}
        var w=Desk("Traiettorie — "+f.Name,510,490);var p=Ui.Stack(Ui.T("CENTRO / MOVIMENTO",19,"#F1EEFF",true),Ui.T("Il centro è la posizione DMX intorno alla quale ruotano le coreografie e gli FX. Impostarlo non muove la testa; il valore entra in uso al prossimo show o FX.",12,"#AABBD4"));
        Slider Field(string name,int value){var label=Ui.T($"{name}: {value}%",12);var x=new Slider{Minimum=0,Maximum=100,Value=value,TickFrequency=1,IsSnapToTickEnabled=true};x.ValueChanged+=(_,_)=>label.Text=$"{name}: {x.Value:0}%";p.Children.Add(label);p.Children.Add(x);return x;}
        var pan=Field("Centro pan",f.ShowPanCenter);var tilt=Field("Centro tilt",f.ShowTiltCenter);var gain=Field("Ampiezza individuale",f.ShowMotionGain);
        p.Children.Add(Ui.Btn("Usa posizione manuale corrente",()=>{pan.Value=f.Pan;tilt.Value=f.Tilt;}));
        p.Children.Add(Ui.Btn("Applica e salva",()=>{if(auto)return;var previous=(f.ShowPanCenter,f.ShowTiltCenter,f.ShowMotionGain);f.ShowPanCenter=(int)pan.Value;f.ShowTiltCenter=(int)tilt.Value;f.ShowMotionGain=(int)gain.Value;if(!SaveNow()){(f.ShowPanCenter,f.ShowTiltCenter,f.ShowMotionGain)=previous;return;}CancelTrackPlan();StopPreset();RefreshOrientation();w.Close();},"#5340A6"));SetDesk(w,p);w.ShowDialog();
    }
}
