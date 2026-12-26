using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PulseLight.Core;

namespace PulseLight;
sealed partial class ConsoleWindow
{
    sealed record FxLayer(Preset Preset,int[] Ids,int Bpm,int Level,bool Motion,long Start,string[] Colors,bool Sync=false,string TrackId="",double OriginBeat=0){public LiveEffectClock PhaseClock{get;}=new();}
    readonly List<FxLayer> fxLayers=new();
    void StopPreset(){deckEditClock=null;fxLayers.Clear();liveSceneStates.Clear();liveRelease.Clear();liveEntry.Clear();UpdateDeckActive();}
    void RemoveFxOwners(IEnumerable<int> ids){var removed=ids.ToHashSet();foreach(int id in removed){liveSceneStates.Remove(id);liveRelease.Remove(id);liveEntry.Remove(id);}for(int i=fxLayers.Count-1;i>=0;i--){var layer=fxLayers[i];var keep=FixtureRouting.Without(layer.Ids,removed);if(keep.Length==0)fxLayers.RemoveAt(i);else fxLayers[i]=layer with{Ids=keep};}}
    void StopScopeFx()=>StopScopeFx(ScopeIds());
    void StopScopeFx(int[] ids){ReleaseLiveOwners(ids);UpdateDeckActive();if(!auto){if(!ambientActive)BeginAmbient();TickAmbient();Refresh();}}
    int MirrorValue(Fixture target,Fixture reference,int value,bool tilt)
    {
        if(!show.MirrorManual || selected.Count<2 || !reference.Moving || target.Id==reference.Id || (tilt&&!show.MirrorTilt))return value;
        return RigGroups.Phase(target)==RigGroups.Phase(reference)?value:100-value;
    }
    void AddAngleSlider(string name,int value,int max,Action<int> change)
    {
        var label=Ui.T($"{name} · {value*max/100.0:0.0}°  /  DMX {value*255/100:000}",12);
        var slider=new Slider{Minimum=0,Maximum=100,Value=value,Margin=new(0,5,0,12),IsSnapToTickEnabled=true,TickFrequency=1};
        slider.ValueChanged+=(_,_)=>{int v=(int)Math.Round(slider.Value);label.Text=$"{name} · {v*max/100.0:0.0}°  /  DMX {v*255/100:000}";change(v);};
        inspector.Children.Add(label);inspector.Children.Add(slider);
    }
    Window Desk(string title,int width,int height)=>new(){Title="PulseLight • "+title,Width=width,Height=height,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.B("#0D1423"),Foreground=Ui.B("#E9EAF4")};
    static CheckBox Toggle(string label,bool value)=>new(){Content=label,IsChecked=value,Foreground=Ui.B("#DCE5F8"),Margin=new(0,6,0,6)};
    static ComboBox Choose(params string[] labels)=>new(){ItemsSource=labels,SelectedIndex=0,Margin=new(4),MinWidth=105};
    static void SetDesk(Window w,StackPanel p){p.Margin=new(20);w.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};}
    void ConfigureGroups()
    {
        var dialog=Desk("Gruppi e sincronizzazione",670,680);
        var stack=Ui.Stack(Ui.T("GROUP ROUTING",23,"#B7A7FF",true),Ui.T("Gruppi artistici A/B/C indipendenti. La mappa alternata PAR e il banco binario di movimento/strobo restano separati. Assegnare C conserva il banco precedente.",13,"#AABBD4"));
        var mode=Toggle("Usa schema alternato per Auto Show (non cambia i gruppi di selezione)",show.UseAlternateGroups);
        var mt=Toggle("Inverti anche il tilt tra teste in fase opposta",show.MirrorTilt);
        var mm=Toggle("Controllo manuale speculare quando sono selezionate entrambe",show.MirrorManual);
        stack.Children.Add(mode);stack.Children.Add(mt);stack.Children.Add(mm);
        var table=new Grid{Margin=new(0,10,0,10)};
        table.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});table.ColumnDefinitions.Add(new(){Width=new(135)});table.ColumnDefinitions.Add(new(){Width=new(135)});
        for(int i=0;i<8;i++)table.RowDefinitions.Add(new(){Height=GridLength.Auto});
        Ui.At(table,Ui.T("FIXTURE",11,"#9AAAC4",true),0);Ui.At(table,Ui.T("Fisico / fase",11,"#9AAAC4",true),0,1);Ui.At(table,Ui.T("Alternato PAR",11,"#9AAAC4",true),0,2);
        var assignments=new List<(Fixture F,ComboBox Group,ComboBox Alternate)>();int row=1;
        foreach(var f in show.Fixtures){var g=Choose("A","B","C");var a=Choose("A","B");g.SelectedIndex=RigGroups.Bank(f);a.SelectedIndex=RigGroups.Phase(f,true);a.IsEnabled=!f.Moving;Ui.At(table,Ui.T(f.Name+" · "+f.Address.ToString("000"),13),row);Ui.At(table,g,row,1);Ui.At(table,a,row,2);assignments.Add((f,g,a));row++;}
        stack.Children.Add(table);
        stack.Children.Add(Ui.Btn("Ripristina gruppi consigliati",()=>{foreach(var item in assignments){var clone=item.F.Copy();clone.Group=clone.Alternate=-1;item.Group.SelectedIndex=RigGroups.Phase(clone);item.Alternate.SelectedIndex=RigGroups.Phase(clone,true);}mode.IsChecked=false;mt.IsChecked=false;mm.IsChecked=true;}));
        stack.Children.Add(Ui.Btn("Applica e salva",()=>{var old=show.Fixtures.Select(f=>f.Copy()).ToArray();var settings=(show.UseAlternateGroups,show.MirrorTilt,show.MirrorManual);foreach(var item in assignments){RigGroups.Assign(item.F,item.Group.SelectedIndex);if(!item.F.Moving)item.F.Alternate=item.Alternate.SelectedIndex;}show.UseAlternateGroups=mode.IsChecked==true;show.MirrorTilt=mt.IsChecked==true;show.MirrorManual=mm.IsChecked==true;if(!SaveNow()){foreach(var f in show.Fixtures){var v=old.Single(x=>x.Id==f.Id);f.Group=v.Group;f.BinaryGroup=v.BinaryGroup;f.Alternate=v.Alternate;}(show.UseAlternateGroups,show.MirrorTilt,show.MirrorManual)=settings;return;}RoutingChanged();dialog.Close();},"#5340A6"));
        SetDesk(dialog,stack);dialog.ShowDialog();
    }
    void CalibratePreview(Fixture f)
    {
        var dialog=Desk("Calibrazione visiva — "+f.Name,530,600);
        var stack=Ui.Stack(Ui.T("ORIENTAMENTO DELLA TESTA",21,"#B7A7FF",true),Ui.T("Solo anteprima: non cambia i valori DMX. Porta la testa manualmente su una posizione nota prima di aprire questo pannello; correggi la direzione disegnata in base al montaggio reale.",13,"#AABBD4"));
        var model=f.Copy();var art=new FixtureArt(model,()=>blackout){Width=200,Height=110};
        var pane=new Border{Background=Ui.B("#162239"),CornerRadius=new(10),Child=art,Margin=new(0,12,0,12)};stack.Children.Add(pane);
        var angle=Ui.T("",13,"#B9D2FF");stack.Children.Add(angle);
        var yaw=new Slider{Minimum=-180,Maximum=180,Value=Math.Clamp(f.PreviewYaw,-180,180),TickFrequency=5,IsSnapToTickEnabled=true};var pitch=new Slider{Minimum=-90,Maximum=90,Value=Math.Clamp(f.PreviewPitch,-90,90),TickFrequency=5,IsSnapToTickEnabled=true};
        var rp=Toggle("Inverti verso del pan in anteprima",f.PreviewReversePan);var rt=Toggle("Inverti verso del tilt in anteprima",f.PreviewReverseTilt);
        void Update(){model.PreviewYaw=yaw.Value;model.PreviewPitch=pitch.Value;model.PreviewReversePan=rp.IsChecked==true;model.PreviewReverseTilt=rt.IsChecked==true;var d=PreviewGeometry.Direction(model);angle.Text=$"Azimut {d.Yaw:0}° · Elevazione {d.Elevation:0}° · Offset {yaw.Value:0}° / {pitch.Value:0}°";art.InvalidateVisual();}
        yaw.ValueChanged+=(_,_)=>Update();pitch.ValueChanged+=(_,_)=>Update();rp.Checked+=(_,_)=>Update();rp.Unchecked+=(_,_)=>Update();rt.Checked+=(_,_)=>Update();rt.Unchecked+=(_,_)=>Update();
        var compass=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(var direction in new[]{("NW",-45d),("N",0d),("NE",45d),("W",-90d),("Reset",double.NaN),("E",90d),("SW",-135d),("S",180d),("SE",135d)}){
            var point=direction;compass.Children.Add(Ui.Btn(point.Item1,()=>{if(double.IsNaN(point.Item2)){yaw.Value=0;pitch.Value=0;Update();return;}double baseYaw=(MotionBounds.Pan(model,model.Pan)-50)*4.5*(rp.IsChecked==true?-1:1);yaw.Value=((point.Item2-baseYaw+540)%360)-180;Update();},"#38516C"));}
        stack.Children.Add(Ui.T("Indica dove punta realmente la testa (vista dall'alto)",12));stack.Children.Add(compass);
        stack.Children.Add(Ui.T("Offset azimut",12));stack.Children.Add(yaw);stack.Children.Add(Ui.T("Offset elevazione",12));stack.Children.Add(pitch);stack.Children.Add(rp);stack.Children.Add(rt);
        stack.Children.Add(Ui.Btn("Azzera orientamento visivo",()=>{yaw.Value=0;pitch.Value=0;rp.IsChecked=false;rt.IsChecked=false;Update();}));
        stack.Children.Add(Ui.Btn("Applica e salva",()=>{f.PreviewYaw=model.PreviewYaw;f.PreviewPitch=model.PreviewPitch;f.PreviewReversePan=model.PreviewReversePan;f.PreviewReverseTilt=model.PreviewReverseTilt;PaintStage();Save();dialog.Close();},"#5340A6"));Update();SetDesk(dialog,stack);dialog.ShowDialog();
    }
    bool TickPreset()
    {
        if(fxLayers.Count==0)return false;
        foreach(var layer in fxLayers){double elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(layer.Start).TotalSeconds;double phase=layer.PhaseClock.Update(elapsed,null,0,layer.Bpm,ShowPace.Factor(show.Music));Effects.Apply(layer.Preset,show.Fixtures.Where(f=>layer.Ids.Contains(f.Id)&&f.Role!=FixtureRole.Disabled).ToList(),phase*60.0/layer.Bpm,layer.Bpm,layer.Level,layer.Motion&&allowMotion&&show.Music.MotionPreferred&&!blackout,show.UseAlternateGroups,show.MirrorTilt,layer.Colors);}
        rhythmText.Text=$"FX PARALLELI · {fxLayers.Count} layer · {fxLayers.Sum(l=>l.Ids.Length)} unità";PaintStage();Push();return true;
    }
}
