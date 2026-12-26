using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    UIElement BuildNexusTrackEditor(){
        var editor=new Expander{Header="TRACCIA NEXUS · cue / previsioni / velocità dei relè",Foreground=Ui.B("#A4F2DE"),
          Content=Ui.Card(Ui.Stack(Ui.T("La partitura PulseLight guida anche gli ESP32: intro, build, drop e beat condivisi. CH7/fumo è una cue separata e CH8 non partecipa.",11,"#AABBD4"),
          nexusTrackState,Ui.Btn("Aggiorna traccia preparata",RefreshNexusTrackEditor),
          new ScrollViewer{Content=nexusTrackRows,MaxHeight=350,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}),"#142136")};
        editor.Expanded+=(_,_)=>RefreshNexusTrackEditor();return editor;
    }
    void RefreshNexusTrackEditor(){
        nexusTrackRows.Children.Clear();var p=CurrentPlan();
        if(p==null){nexusTrackRows.Children.Add(Ui.T("Collega Pulse Music e prepara un brano prima di modificare la traccia.",12));return;}
        NexusPlan(p);
        var perTrackSpeed=new ComboBox{ItemsSource=new[]{0,100,150,200,250,340,450,600,850,1200},
            SelectedItem=nexusOptions.TrackHoldMs.GetValueOrDefault(p.TrackId,0),Width=130};
        perTrackSpeed.SelectionChanged+=(_,_)=>{if(perTrackSpeed.SelectedItem is int v){
            if(v==0)nexusOptions.TrackHoldMs.Remove(p.TrackId);
            else nexusOptions.TrackHoldMs[p.TrackId]=v;
            InvalidateNexusTrack(p.TrackId);nexusOptions.Save();scoreStrip.InvalidateVisual();}};
        var speedRow=new StackPanel{Orientation=Orientation.Horizontal};
        speedRow.Children.Add(Ui.T("Tempo minimo brano (ms · 0 = impostazioni ESP)",11,"#AABBD4"));
        speedRow.Children.Add(perTrackSpeed);nexusTrackRows.Children.Add(speedRow);
        nexusTrackRows.Children.Add(Ui.T("Il DMX e lo strobo DMX seguono le loro partiture senza questo limite. Le lampade a relè non fanno stroboscopia rapida.",10,"#C7B4AF"));
        if(!nexusOptions.TrackPatterns.TryGetValue(p.TrackId,out var mapping))nexusOptions.TrackPatterns[p.TrackId]=mapping=new();
        foreach(var phrase in p.Score.Cues){int index=phrase.Phrase;
            var row=new DockPanel{Margin=new(0,3,0,3)};
            var name=Ui.T($"{TimeSpan.FromSeconds(phrase.Start):mm\\:ss} · {phrase.Section} · {phrase.Look}",11,"#E7EFF9");
            DockPanel.SetDock(name,Dock.Left);row.Children.Add(name);
            var combo=new ComboBox{ItemsSource=Enum.GetValues<NexusPattern>(),Width=150,SelectedItem=mapping.GetValueOrDefault(index,NexusPattern.Automatic),Margin=new(7,0,0,0)};
            combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is NexusPattern pattern){
                 if(pattern==NexusPattern.Automatic)mapping.Remove(index);else mapping[index]=pattern;
                 InvalidateNexusTrack(p.TrackId);nexusOptions.Save();scoreStrip.InvalidateVisual();
            }};
            DockPanel.SetDock(combo,Dock.Right);row.Children.Add(combo);nexusTrackRows.Children.Add(row);
        }
    }
}
