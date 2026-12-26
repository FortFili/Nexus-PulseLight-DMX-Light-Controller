using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    void EditMotionBounds(Fixture f){
        if(!f.Moving)return;
        if(output!=null||laserOut.IsEnabled){MessageBox.Show("Disarma laser e scollega DMX prima di impostare i limiti. L'anteprima può continuare.");return;}
        var w=Desk("Limiti pan / tilt — "+f.Name,700,780);
        var root=Ui.Stack(Ui.T("ZONA DI MOVIMENTO",24,"#C7BAFF",true),Ui.T("Limiti indipendenti in percentuale del comando DMX. Usa min e max diversi per escludere il lato del muro. Non sono un sistema di rilevamento ostacoli: verifica il montaggio e il percorso reale con laser disarmato, senza pubblico.",12,"#AABBD4"));
        var model=f.Copy();model.X=.5;model.Y=.5;model.Intensity=45;model.Color="#9FC9FF";model.Ring=0;model.White=0;
        var sketch=new StageBeams(new[]{model},()=>false){Width=440,Height=165,HorizontalAlignment=HorizontalAlignment.Center};
        var art=new FixtureArt(model,()=>false){HorizontalAlignment=HorizontalAlignment.Center};
        var readout=Ui.T("",12,"#B9D2FF",true);var validation=Ui.T("",12,"#F8BB6B",true);
        root.Children.Add(Ui.Card(Ui.Stack(sketch,art,readout,validation),"#101B2A"));
        Slider Field(StackPanel parent,string name,int value){var t=Ui.T(name+" · "+value+"%",12);var s=new Slider{Minimum=0,Maximum=100,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,5,0,9)};s.ValueChanged+=(_,_)=>t.Text=$"{name} · {s.Value:0}%";parent.Children.Add(t);parent.Children.Add(s);return s;}
        var axes=new UniformGrid{Columns=2};var horizontal=Ui.Stack(Ui.T("PAN / ORIZZONTALE",13,"#9FC9FF",true));var vertical=Ui.Stack(Ui.T("TILT / VERTICALE",13,"#D4A8FF",true));horizontal.Margin=new(0,0,10,0);vertical.Margin=new(10,0,0,0);
        var minP=Field(horizontal,"Minimo",f.PanMin);var maxP=Field(horizontal,"Massimo",f.PanMax);var minT=Field(vertical,"Minimo",f.TiltMin);var maxT=Field(vertical,"Massimo",f.TiltMax);
        axes.Children.Add(horizontal);axes.Children.Add(vertical);root.Children.Add(Ui.Card(axes));
        var mount=Toggle("Testa capovolta · ruota di 180° la simulazione",f.Suspended);
        var revP=Toggle("Inverti PAN in uscita",f.ReversePanOutput);
        var revT=Toggle("Inverti TILT in uscita",f.ReverseTiltOutput);
        var opts=Ui.Stack(mount,revP,revT,Ui.T("I limiti si riferiscono ai comandi DMX fisici. Capovolta cambia il disegno. Inverti solo gli assi che si muovono al contrario. Il margine restringe tutti e quattro i lati.",11,"#AABBD4"));
        var margin=Field(opts,"Margine interno",f.WallMargin);margin.Maximum=20;root.Children.Add(opts);
        var test=Ui.Stack(Ui.T("PROVA VIRTUALE · non invia DMX",13,"#7CDBB8",true));var testP=Field(test,"Pan richiesto",f.Pan);var testT=Field(test,"Tilt richiesto",f.Tilt);
        root.Children.Add(Ui.Card(test));
        var apply=Ui.Btn("Salva limiti individuali",()=>{},"#5340A6");
        void Preview(){
            bool valid=minP.Value+2*margin.Value<=maxP.Value&&minT.Value+2*margin.Value<=maxT.Value;apply.IsEnabled=valid;
            if(!valid){validation.Text="Controlla i limiti. Ogni intervallo deve contenere almeno due volte il margine.";return;}
            model.PanMin=(int)minP.Value;model.PanMax=(int)maxP.Value;model.TiltMin=(int)minT.Value;model.TiltMax=(int)maxT.Value;model.Pan=(int)testP.Value;model.Tilt=(int)testT.Value;
            model.WallMargin=(int)margin.Value;model.Suspended=mount.IsChecked==true;
            model.ReversePanOutput=revP.IsChecked==true;model.ReverseTiltOutput=revT.IsChecked==true;
            double p=MotionBounds.OutputPan(model,model.Pan),t=MotionBounds.OutputTilt(model,model.Tilt);var aim=PreviewGeometry.Direction(model);
            readout.Text=$"Comando limitato: pan {p:0}% / tilt {t:0}% · DMX {MotionBounds.PanByte(model)} / {MotionBounds.TiltByte(model)}\nAnteprima: azimut {aim.Yaw:0}° · elevazione {aim.Elevation:0}°";
            validation.Text=testP.Value<minP.Value+margin.Value||testP.Value>maxP.Value-margin.Value||testT.Value<minT.Value+margin.Value||testT.Value>maxT.Value-margin.Value?"La posizione richiesta viene limitata al settore configurato.":"Posizione all'interno dei limiti configurati.";
            art.InvalidateVisual();sketch.InvalidateVisual();
        }
        foreach(var box in new[]{mount,revP,revT})box.Click+=(_,_)=>Preview();
        foreach(var slider in new[]{minP,maxP,minT,maxT,testP,testT,margin})slider.ValueChanged+=(_,_)=>Preview();
        var reset=new UniformGrid{Columns=2};reset.Children.Add(Ui.Btn("Ripristina campo intero",()=>{margin.Value=0;minP.Value=0;maxP.Value=100;minT.Value=0;maxT.Value=100;}));reset.Children.Add(Ui.Btn("Prova centro dei limiti",()=>{if(minP.Value<=maxP.Value&&minT.Value<=maxT.Value){testP.Value=Math.Round((minP.Value+maxP.Value)/2);testT.Value=Math.Round((minT.Value+maxT.Value)/2);}}));root.Children.Add(reset);
        apply.Click+=(_,_)=>{
            if(output!=null||laserOut.IsEnabled||!apply.IsEnabled)return;
            var oldMount=(f.WallMargin,f.Suspended,f.ReversePanOutput,f.ReverseTiltOutput);
            (f.WallMargin,f.Suspended,f.ReversePanOutput,f.ReverseTiltOutput)=(model.WallMargin,model.Suspended,model.ReversePanOutput,model.ReverseTiltOutput);
            var old=(f.PanMin,f.PanMax,f.TiltMin,f.TiltMax);
            f.PanMin=model.PanMin;f.PanMax=model.PanMax;f.TiltMin=model.TiltMin;f.TiltMax=model.TiltMax;
            if(!SaveNow()){(f.WallMargin,f.Suspended,f.ReversePanOutput,f.ReverseTiltOutput)=oldMount;(f.PanMin,f.PanMax,f.TiltMin,f.TiltMax)=old;return;}
            RenderInspector();PaintStage();RefreshOrientation();w.Close();
        };
        root.Children.Add(apply);root.Children.Add(Ui.T("Vale per Auto Show, FX, scene, comando manuale, monitor DMX e anteprima. Le partiture non sono rigenerate. Al collegamento fisico il dispositivo può comunque muoversi; il software non misura la posizione reale.",11,"#AABBD4"));
        Preview();SetDesk(w,root);w.ShowDialog();
    }
}
