using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using PulseLight.Core;
namespace PulseLight;

// Purely visual rotation of stage objects; does NOT send pan, tilt, strobe or relay commands.
sealed partial class ConsoleWindow {
    static int NormalizeStageAngle(int deg)=>(deg%360+360)%360;
    void UpdateDmxStageAngle(Fixture fixture,int angle){
        fixture.StageRotationDeg=NormalizeStageAngle(angle);
        if(dmxStageItems.TryGetValue(fixture.Id,out var visual))
            visual.RenderTransform=new RotateTransform(fixture.StageRotationDeg);
        SaveNow();
    }
    void UpdateNexusStageAngle(string id,int angle){
        show.NexusStage[id].RotationDeg=NormalizeStageAngle(angle);
        if(nexusStageItems.TryGetValue(id,out var visual))
            visual.RenderTransform=new RotateTransform(show.NexusStage[id].RotationDeg);
        SaveNow();
    }
    // Inspector width is user-resizable: use a two-column grid instead of
    // four compressed buttons, so labels are never cropped on narrow screens.
    static StackPanel RotationEditor(string title,Func<int> read,Action<int> change){
        var controls=Ui.Stack(Ui.T(title,12,"#79DCC1",true));
        controls.Children.Add(Ui.T("Orientamento sul palco (0–359°). Non modifica i comandi fisici.",11,"#9CB6D4"));
        var input=Ui.Box(read().ToString(System.Globalization.CultureInfo.InvariantCulture));
        input.ToolTip="Inserisci un angolo intero tra 0 e 359 gradi";
        input.MinHeight=33;
        controls.Children.Add(input);
        var actions=new UniformGrid{Columns=2,Rows=2,Margin=new Thickness(0,4,0,4)};
        void Apply(int delta){change(NormalizeStageAngle(read()+delta));input.Text=read().ToString();}
        Button AddStep(string label,int delta,string help){
            var button=Ui.Btn(label,()=>Apply(delta),"#294359");
            button.MinHeight=38;button.FontSize=12;
            button.Padding=new Thickness(6,7,6,7);
            button.ToolTip=help;
            actions.Children.Add(button);
            return button;
        }
        AddStep("−15°",-15,"Ruota di 15 gradi verso sinistra");
        AddStep("+15°",15,"Ruota di 15 gradi verso destra");
        AddStep("−90°",-90,"Ruota di 90 gradi verso sinistra");
        AddStep("+90°",90,"Ruota di 90 gradi verso destra");
        controls.Children.Add(actions);
        void ApplyInput(){
            if(!int.TryParse(input.Text,System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,out var degrees)){
                MessageBox.Show("Inserisci un angolo intero in gradi.");return;
            }
            change(NormalizeStageAngle(degrees));input.Text=read().ToString();
        }
        input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Return){ApplyInput();e.Handled=true;}};
        var bottom=new UniformGrid{Columns=2,Margin=new Thickness(0,3,0,0)};
        var reset=Ui.Btn("Azzera (0°)",()=>{change(0);input.Text="0";},"#294359");
        reset.MinHeight=40;reset.FontSize=12;reset.Padding=new Thickness(6,7,6,7);
        var save=Ui.Btn("Applica angolo",ApplyInput,"#295D53");
        save.MinHeight=40;save.FontSize=12;save.Padding=new Thickness(6,7,6,7);
        bottom.Children.Add(reset);bottom.Children.Add(save);
        controls.Children.Add(bottom);
        return controls;
    }
    void AddDmxRotationEditor(StackPanel target,Fixture fixture){
        var expander=new Expander{Header="PALCO · POSIZIONE E ROTAZIONE",IsExpanded=false,
            Foreground=Ui.B("#E3E9F7"),Margin=new Thickness(0,12,0,8),
            Content=RotationEditor("Rotazione simbolo DMX (non pan/tilt)",
                ()=>fixture.StageRotationDeg,v=>UpdateDmxStageAngle(fixture,v))};
        target.Children.Add(expander);
    }
    void AddNexusRotationEditor(StackPanel target,string id){
        target.Children.Add(Ui.Card(RotationEditor("Rotazione simbolo NEXUS (gradi)",
            ()=>show.NexusStage[id].RotationDeg,v=>UpdateNexusStageAngle(id,v)),"#1A2A38"));
    }
}
