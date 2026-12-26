using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    // Inspection only: no fixture mutation, DMX output or new motion command.
    void ShowHeadAudit(){
        var plan=CurrentPlan();var sent=output?.LastSent;var heads=show.Fixtures.Where(f=>f.Moving).OrderBy(f=>f.Address).ToArray();
        var lines=new List<string>{"Diagnostica offline · nessun comando inviato", "Confronto configurazione e partitura compilata, non misure dei motori reali.", ""};
        foreach(var f in heads){
            lines.Add($"{f.Name} · indirizzo {f.Address} · ID {f.Id}");
            lines.Add($"Ruolo: {f.Role} · zona: {f.Zone} · centro PAN/TILT: {f.ShowPanCenter}/{f.ShowTiltCenter} · gain movimento: {f.ShowMotionGain}%");
            lines.Add($"Calibrazione R/G/B/W: {f.RedGain}/{f.GreenGain}/{f.BlueGain}/{f.WhiteGain}% · palette indipendente: {show.Music.IndependentHeadPalette} · anello consentito: {show.Music.Rings}");
            try{var dmx=DesiredFrame();if(f.Address>0&&f.Address+12<=512)lines.Add($"Frame richiesto CH4 dimmer={dmx[f.Address+3]} · CH5 shutter={dmx[f.Address+4]} · CH6–9 RGBW={dmx[f.Address+5]}/{dmx[f.Address+6]}/{dmx[f.Address+7]}/{dmx[f.Address+8]} · CH11 ring={dmx[f.Address+10]}");}catch(Exception ex){lines.Add("Frame non disponibile: "+ex.Message);}
            if(sent!=null&&f.Address>0&&f.Address+12<sent.Length)lines.Add($"TX driver CH4 dimmer={sent[f.Address+3]} · CH5 shutter={sent[f.Address+4]} · CH6–9 RGBW={sent[f.Address+5]}/{sent[f.Address+6]}/{sent[f.Address+7]}/{sent[f.Address+8]} · CH11 ring={sent[f.Address+10]} (non lettura linea DMX)");
            if(f.RedGain==0||f.WhiteGain==0)lines.Add("ATTENZIONE: calibrazione R o W a zero; il colore fisico può differire dalla partitura.");
            if(plan!=null&&performances.TryGetValue(plan.TrackId,out var performance)){
                int index=Array.IndexOf(performance.FixtureIds,f.Id);
                if(index>=0&&performance.FrameCount>0){
                    var first=performance.At(0,index);int minP=first.Pan,maxP=first.Pan,minT=first.Tilt,maxT=first.Tilt,changes=0;int redDominant=0,greenDominant=0,blueDominant=0,whiteDominant=0,dark=0,ringOn=0,other=0;var prior=first;
                    for(int i=0;i<performance.FrameCount;i++){var k=performance.At(i,index);minP=Math.Min(minP,k.Pan);maxP=Math.Max(maxP,k.Pan);minT=Math.Min(minT,k.Tilt);maxT=Math.Max(maxT,k.Tilt);if(k.Pan!=prior.Pan||k.Tilt!=prior.Tilt)changes++;prior=k;
                        if(k.Level==0){dark++;continue;}if(k.Ring>0)ringOn++;
                        if(k.White>=Math.Max(k.R,Math.Max(k.G,k.B))&&k.White>0)whiteDominant++;
                        else if(k.R>k.G&&k.R>k.B)redDominant++;else if(k.G>k.R&&k.G>k.B)greenDominant++;else if(k.B>k.R&&k.B>k.G)blueDominant++;else other++;}
                    lines.Add($"Frame RGBW compilati (dominanza): R={redDominant} G={greenDominant} B={blueDominant} W={whiteDominant} misti={other} spenti={dark} ring={ringOn}");
                    lines.Add($"Partitura: PAN {minP}–{maxP}, TILT {minT}–{maxT}; keyframe con variazione: {changes}/{performance.FrameCount-1}");
                }
            }else lines.Add("Prepara un brano per confrontare la partitura.");
            lines.Add("");
        }
        lines.Add("Entrambe le teste condividono il limitatore software di movimento. Un comportamento diverso della testa 81 può dipendere anche da configurazione, modalità o meccanica. Il rapporto non certifica la compatibilità fisica.");
        var text=string.Join(Environment.NewLine,lines);
        var window=new Window{Title="PulseLight · Diagnostica teste",Width=670,Height=510,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ui.B("#121827"),Foreground=Ui.B("#E9EAF4")};
        var body=Ui.Stack(Ui.T(text,13,"#DCE5F8"),Ui.Btn("Copia rapporto",()=>Clipboard.SetText(text),"#38516C"));body.Margin=new Thickness(18);window.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};window.ShowDialog();
    }
}
