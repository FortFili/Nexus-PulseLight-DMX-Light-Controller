using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly ComboBox quickGroup=new(){Width=155,Margin=new(3),DisplayMemberPath="Name"};
    void RefreshRoutingScopes(){
        var name=(quickGroup.SelectedItem as FixtureGroup)?.Name;
        quickGroup.ItemsSource=null;quickGroup.ItemsSource=show.Groups;quickGroup.SelectedItem=show.Groups.FirstOrDefault(g=>g.Name==name);
        int prior=deckScope.SelectedIndex;string? priorGroup=prior>=7?deckScope.SelectedItem?.ToString():null;
        deckScope.ItemsSource=new[]{"Selezione corrente","Tutti i dispositivi","Solo PAR","Solo teste","Gruppo A","Gruppo B","Gruppo C"}.Concat(show.Groups.Select(g=>"★ "+g.Name)).ToArray();
        deckScope.SelectedIndex=priorGroup==null?Math.Clamp(prior,0,6):Math.Max(0,deckScope.Items.IndexOf(priorGroup));RefreshStrobeGroups();
    }
    void SelectQuickGroup(){if(quickGroup.SelectedItem is FixtureGroup g)Group(f=>g.Ids.Contains(f.Id));}
    void RoutingChanged(bool musical=true,bool changed=true){
        if(changed&&output!=null){DisarmStrobe();DisarmLaser();}
        RefreshRoutingScopes();Refresh();
        if(!musical)return;
        if(client!=null&&link!=null&&currentTrackId!="")RequestRebuild(false);
        else if(!auto)CancelTrackPlan();
    }
    void CustomRouting(){
        var dialog=Desk("Gruppi e ruoli · patch artistica",1000,790);
        var groups=show.Groups.Select(g=>new FixtureGroup{Name=g.Name,Ids=g.Ids.ToArray()}).ToList();
        var rig=show.Fixtures.Select(f=>f.Copy()).ToList();
        var root=Ui.Stack(Ui.T("FIXTURE ROUTING / GROUP LAB",23,"#C7BAFF",true),Ui.T("Crea gruppi sovrapponibili per selezionare le luci. Negli effetti paralleli una luce appartiene a un solo effetto alla volta: l'ultimo assegnato prevale. I ruoli musicali vengono ricomposti in background alla conferma; la timeline attuale resta attiva fino alla sostituzione. I gruppi personalizzati sono disponibili subito per i comandi live.",12,"#AABBD4"));
        var groupPicker=new ComboBox{DisplayMemberPath="Name",Margin=new(0,8,0,4)};var groupName=Ui.Box();var checks=new Dictionary<int,CheckBox>();
        var members=new UniformGrid{Columns=2};foreach(var f in rig){var c=Toggle(f.Name,false);checks[f.Id]=c;members.Children.Add(c);}
        void ResetPicker(FixtureGroup? g){groupPicker.ItemsSource=null;groupPicker.ItemsSource=groups;groupPicker.SelectedItem=g;if(g==null){groupName.Text="";foreach(var c in checks.Values)c.IsChecked=false;}}
        groupPicker.SelectionChanged+=(_,_)=>{if(groupPicker.SelectedItem is FixtureGroup g){groupName.Text=g.Name;foreach(var c in checks)c.Value.IsChecked=g.Ids.Contains(c.Key);}};
        root.Children.Add(Ui.Card(Ui.Stack(Ui.T("01 / GRUPPI PERSONALIZZATI",14,"#B7A7FF",true),groupPicker,Ui.T("Nome",11),groupName,members,Ui.Btn("Nuovo / svuota editor",()=>ResetPicker(null)),Ui.Btn("Crea o modifica gruppo",()=>{var g=new FixtureGroup{Name=groupName.Text.Trim(),Ids=checks.Where(x=>x.Value.IsChecked==true).Select(x=>x.Key).ToArray()};var old=groupPicker.SelectedItem as FixtureGroup;if(!g.Valid(rig)||groups.Any(x=>x!=old&&x.Name.Equals(g.Name,StringComparison.OrdinalIgnoreCase))||(old==null&&groups.Count>=40)){MessageBox.Show("Nome unico (max 40 caratteri), almeno una luce, massimo 40 gruppi.");return;}if(old!=null)groups[groups.IndexOf(old)]=g;else groups.Add(g);ResetPicker(g);},"#5340A6"),Ui.Btn("Elimina gruppo selezionato",()=>{if(groupPicker.SelectedItem is FixtureGroup g){groups.Remove(g);ResetPicker(null);}}))));ResetPicker(groups.FirstOrDefault());
        var body=Ui.Stack(Ui.T("02 / ASSEGNAZIONI MUSICALI",14,"#B7A7FF",true),Ui.T("Independent: coreografia normale. Bass / Melody / Detail: banda musicale. Wash: fondo morbido. Accent: accenti. Disabled: esclusa dalla regia. Slot 0–6: ordine delle onde; -1 automatico. Shift: variante cromatica. Gain: limite relativo. Pattern: Auto, Wash, Wave, Counter, Relay o Detail. I pattern si sovrappongono alla regia, senza conflitti tra gruppi.",12,"#AABBD4"));
        var table=new Grid();foreach(double w in new[]{116d,115d,94d,58d,58d,70d,68d,68d})table.ColumnDefinitions.Add(new(){Width=new GridLength(w)});for(int i=0;i<rig.Count+1;i++)table.RowDefinitions.Add(new(){Height=GridLength.Auto});
        string[] labels=["Luce","Ruolo","Pattern","Slot","Shift","Gain %","Fisico","Alt. PAR"];for(int i=0;i<labels.Length;i++)Ui.At(table,Ui.T(labels[i],11,"#9AAAC4",true),0,i);
        var rows=new List<(Fixture F,ComboBox Role,ComboBox Zone,ComboBox Slot,ComboBox Shift,ComboBox Gain,ComboBox Physical,ComboBox Alternate)>();int row=1;
        foreach(var f in rig){var role=new ComboBox{ItemsSource=Enum.GetValues<FixtureRole>(),SelectedItem=f.Role,Margin=new(3)};var zone=new ComboBox{ItemsSource=Enum.GetValues<ZonePattern>(),SelectedItem=f.Zone,Margin=new(3)};var slot=new ComboBox{ItemsSource=Enumerable.Range(-1,8),SelectedItem=f.PhraseSlot,Margin=new(3)};var shift=new ComboBox{ItemsSource=Enumerable.Range(0,6),SelectedItem=f.ColorShift,Margin=new(3)};var gain=new ComboBox{ItemsSource=Enumerable.Range(0,101),SelectedItem=f.MusicGain,Margin=new(3)};Ui.At(table,Ui.T(f.Name,12),row);Ui.At(table,role,row,1);Ui.At(table,zone,row,2);Ui.At(table,slot,row,3);Ui.At(table,shift,row,4);Ui.At(table,gain,row,5);var physical=Choose("A","B","C");var alternate=Choose("A","B");physical.MinWidth=45;alternate.MinWidth=45;physical.SelectedIndex=RigGroups.Bank(f);alternate.SelectedIndex=RigGroups.Phase(f,true);alternate.IsEnabled=!f.Moving;Ui.At(table,physical,row,6);Ui.At(table,alternate,row,7);rows.Add((f,role,zone,slot,shift,gain,physical,alternate));row++;}body.Children.Add(table);var alternateMode=Toggle("Usa schema alternato PAR nella regia",show.UseAlternateGroups);body.Children.Add(alternateMode);body.Children.Add(Ui.T("Fisico = gruppo A/B/C per selezione e coreografia; Alt. PAR = mappa binaria distinta per parità. Movimento speculare e strobo conservano il routing binario di sicurezza.",12,"#AABBD4"));
        var batchRole=new ComboBox{ItemsSource=Enum.GetValues<FixtureRole>(),SelectedIndex=0,Margin=new(3)};var batchZone=new ComboBox{ItemsSource=Enum.GetValues<ZonePattern>(),SelectedIndex=0,Margin=new(3)};var batchSlot=new ComboBox{ItemsSource=Enumerable.Range(-1,8),SelectedIndex=0,Margin=new(3)};
        body.Children.Add(Ui.T("Assegna ruolo, pattern e slot al gruppo selezionato sopra",11,"#9AAAC4",true));var batch=new UniformGrid{Columns=3};batch.Children.Add(batchRole);batch.Children.Add(batchZone);batch.Children.Add(batchSlot);body.Children.Add(batch);body.Children.Add(Ui.Btn("Applica ruolo/slot ai membri",()=>{if(groupPicker.SelectedItem is not FixtureGroup g){MessageBox.Show("Seleziona un gruppo.");return;}foreach(var r in rows.Where(r=>g.Ids.Contains(r.F.Id))){r.Role.SelectedItem=batchRole.SelectedItem;r.Zone.SelectedItem=batchZone.SelectedItem;r.Slot.SelectedItem=batchSlot.SelectedItem;}}));body.Children.Add(Ui.Btn("Assegna slot progressivi al gruppo",()=>{if(groupPicker.SelectedItem is not FixtureGroup g)return;int n=0;foreach(var rowItem in rows.Where(x=>g.Ids.Contains(x.F.Id)).OrderBy(x=>x.F.X).ThenBy(x=>x.F.Y).ThenBy(x=>x.F.Id))rowItem.Slot.SelectedItem=n++;}));root.Children.Add(Ui.Card(body));
        root.Children.Add(Ui.Btn("Applica e salva · ricomposizione senza stop",()=>{
            foreach(var r in rows){r.F.Role=(FixtureRole)r.Role.SelectedItem;r.F.Zone=(ZonePattern)r.Zone.SelectedItem;r.F.PhraseSlot=(int)r.Slot.SelectedItem;r.F.ColorShift=(int)r.Shift.SelectedItem;r.F.MusicGain=(int)r.Gain.SelectedItem;RigGroups.Assign(r.F,r.Physical.SelectedIndex);r.F.Alternate=r.F.Moving?r.F.Alternate:r.Alternate.SelectedIndex;}
            var oldAlternate=show.UseAlternateGroups;var oldGroups=show.Groups;var oldFixtures=show.Fixtures.Select(f=>f.Copy()).ToArray();show.Groups=groups;show.UseAlternateGroups=alternateMode.IsChecked==true;
            foreach(var f in show.Fixtures){var v=rig.Single(x=>x.Id==f.Id);f.Role=v.Role;f.Zone=v.Zone;f.PhraseSlot=v.PhraseSlot;f.ColorShift=v.ColorShift;f.MusicGain=v.MusicGain; if(RigGroups.Bank(f)!=v.Group)RigGroups.Assign(f,v.Group);if(!f.Moving&&RigGroups.Phase(f,true)!=v.Alternate)f.Alternate=v.Alternate;}
            if(!SaveNow()){show.Groups=oldGroups;show.UseAlternateGroups=oldAlternate;foreach(var f in show.Fixtures){var v=oldFixtures.Single(x=>x.Id==f.Id);f.Role=v.Role;f.Zone=v.Zone;f.PhraseSlot=v.PhraseSlot;f.ColorShift=v.ColorShift;f.MusicGain=v.MusicGain;f.Group=v.Group;f.BinaryGroup=v.BinaryGroup;f.Alternate=v.Alternate;}return;}bool musical=oldAlternate!=show.UseAlternateGroups||show.Fixtures.Any(f=>{var old=oldFixtures.Single(x=>x.Id==f.Id);return f.Role!=old.Role||f.Zone!=old.Zone||f.PhraseSlot!=old.PhraseSlot||f.ColorShift!=old.ColorShift||f.MusicGain!=old.MusicGain||f.Group!=old.Group||f.Alternate!=old.Alternate;});bool groupChanged=oldGroups.Count!=groups.Count||oldGroups.Where((g,i)=>i>=groups.Count||g.Name!=groups[i].Name||!g.Ids.SequenceEqual(groups[i].Ids)).Any();RoutingChanged(musical,musical||groupChanged);dialog.Close();},"#5340A6"));
        SetDesk(dialog,root);dialog.ShowDialog();
    }
}
