using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow {
    UIElement BuildDirectorControls(){
        var c=show.Music;
        var panel=Ui.Stack(Ui.T("PULSE MUSIC · PAR",15,"#BBADFF",true));
        void Note(string message){
            var t=Ui.T(message,12,"#BDC8DE");t.TextWrapping=TextWrapping.Wrap;panel.Children.Add(t);
        }
        CheckBox Option(string name,bool value,Action<bool> apply){
            var box=Toggle(name,value);
            void Update(){apply(box.IsChecked==true);}
            box.Checked+=(_,_)=>Update();box.Unchecked+=(_,_)=>Update();
            panel.Children.Add(box);return box;
        }
        Slider Scale(string title,int value,int min,int max,int tick,string unit,Action<int> set){
            var label=Ui.T("",12,"#C5DCF8");
            var slide=new Slider{Minimum=min,Maximum=max,TickFrequency=tick,IsSnapToTickEnabled=true,
                Value=value,Margin=new(0,4,0,10)};
            void ShowValue()=>label.Text=$"{title} · {slide.Value:0} {unit}";
            slide.ValueChanged+=(_,_)=>{set((int)slide.Value);ShowValue();};
            ShowValue();panel.Children.Add(label);panel.Children.Add(slide);return slide;
        }
        void Routing(){DisarmStrobe();Push();UpdateSessionReadout();}
        Option("Atmosfera automatica in pausa su Pulse Music",c.PauseAtmosphere,v=>c.PauseAtmosphere=v);
        Note("In pausa i LED cambiano lentamente colore. Gli ESP seguono la scena di attesa, salvo comando fisso. Alla ripresa torna la regia musicale.");
        Option("Tutti i PAR sui drop",c.AllParsOnDrop,v=>{c.AllParsOnDrop=v;Routing();});
        Option("Tutti i PAR anche sugli altri accenti",c.AllParsOnBeat,v=>{c.AllParsOnBeat=v;Routing();});
        Note("Con Spatial o Hybrid lo strobo PAR usa almeno una coppia quando disponibile. Le selezioni, i gruppi espliciti e le teste restano separati. Dopo una modifica al routing riabilita Strobo.");
        Scale("CH5 dedicato alle teste confermate",c.StrobeHeadSpeed,0,255,1,"",v=>{c.StrobeHeadSpeed=v;Routing();});
        Note("0 segue la velocità PAR. Usa un valore dedicato solo se verificato sul tuo modello. Il consenso CH5 delle teste rimane necessario.");
        Option("Coppie di colori coordinate · PULSE e digitale",c.PairedColors,v=>c.PairedColors=v);
        Note("Due colori per frase. Il verde ha un secondo colore di risposta. Scene e palette personalizzate hanno la precedenza.");
        Scale("Forza del flash luminoso",c.PulseFlashMix,0,100,5,"%",v=>c.PulseFlashMix=v);
        panel.Children.Add(Ui.T("ASCOLTO DIGITALE · WASAPI",15,"#89DDC6",true));
        Note("Valori più alti di dissolvenza e intervallo rendono il risultato più morbido. La velocità è relativa al ritmo della regia. I limiti dei singoli ESP rimangono prioritari.");
        var fade=Scale("Dissolvenza colore · attacco luce più rapido",c.DigitalBlendMs,0,600,10,"ms",v=>c.DigitalBlendMs=v);
        var pace=Scale("Velocità disegni PAR",c.DigitalPace,25,100,5,"%",v=>c.DigitalPace=v);
        var mix=Scale("Contrasto inseguimenti",c.DigitalChaseMix,0,100,5,"%",v=>c.DigitalChaseMix=v);
        var color=Scale("Cambio palette ogni",c.DigitalColorBeats,1,16,1,"battiti",v=>c.DigitalColorBeats=v);
        var esp=Scale("Passo minimo effetti ESP",c.DigitalEspMinMs,100,1000,10,"ms",v=>c.DigitalEspMinMs=v);
        var white=Option("Accenti bianchi digitali",c.DigitalWhiteHits,v=>c.DigitalWhiteHits=v);
        Option("Consenti strobo digitale sui colpi forti",c.DigitalShutter,v=>{c.DigitalShutter=v;digitalAccent.Reset();Routing();});
        var threshold=Scale("Energia minima per lo strobo",c.DigitalAccentThreshold,36,100,1,"%",v=>c.DigitalAccentThreshold=v);
        var rest=Scale("Intervallo fra attacchi strobo",c.DigitalAccentPauseMs,750,8000,50,"ms",v=>c.DigitalAccentPauseMs=v);
        Note("Lo strobo richiede anche il profilo completo e l’armo di sessione. I tre profili seguenti regolano solo la dinamica digitale.");
        void PresetValues(int smooth,int speed,int weight,int beats,int delay,int energy,int gap){
            fade.Value=smooth;pace.Value=speed;mix.Value=weight;color.Value=beats;
            esp.Value=delay;threshold.Value=energy;rest.Value=gap;white.IsChecked=false;
        }
        panel.Children.Add(Ui.Btn("Morbido",()=>PresetValues(360,35,25,8,450,86,4500)));
        panel.Children.Add(Ui.Btn("Equilibrato · predefinito",()=>PresetValues(80,95,70,4,150,65,2000)));
        panel.Children.Add(Ui.Btn("Dinamico",()=>PresetValues(60,100,85,2,150,65,1600)));
        panel.Children.Add(Ui.T("LASER · MODALITÀ INIZIALE",15,"#BBADFF",true));
        var mode=new ComboBox{ItemsSource=Enum.GetValues<LaserPreviewMode>(),SelectedItem=c.LaserStartMode};
        mode.SelectionChanged+=(_,_)=>{if(mode.SelectedItem is LaserPreviewMode m)c.LaserStartMode=m;};
        panel.Children.Add(mode);Note("Music è la scelta iniziale. La preferenza vale dal prossimo avvio. Il canale fisico riparte disarmato.");
        panel.Children.Add(Ui.Btn("Salva preferenze",()=>PersistDirectorPreferences(true),"#28584F"));
        return panel;
    }
}
