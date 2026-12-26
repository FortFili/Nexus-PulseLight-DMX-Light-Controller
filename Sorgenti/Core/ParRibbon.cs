namespace PulseLight.Core;

// Colour-only overlapping ribbon: continuous baseline, individual handover,
// collective colour resolution, then return to baseline. Never emits shutter commands.
public static class ParRibbon
{
    public const double CycleBeats=8;
    static double Ease(double x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    public static double Weight(double beat,int index,int count,bool reverse=false){
        if(!double.IsFinite(beat)||beat<0||count<1||index<0||index>=count)return 0;
        if(reverse)index=count-1-index;
        double q=(beat%CycleBeats)/CycleBeats*(count+3);
        int step=(int)Math.Floor(q);double blend=Ease(q-step);
        double State(int s)=>s==0||s>=count+3?0:s==count+2?1:s==index+1||s==index+2?1:0;
        return State(step)*(1-blend)+State(step+1)*blend;
    }
    public static Fixture[] Order(IEnumerable<Fixture> fixtures)=>fixtures.Where(f=>!f.Moving).OrderBy(f=>f.PhraseSlot<0?int.MaxValue:f.PhraseSlot).ThenBy(f=>f.X).ThenBy(f=>f.Y).ThenBy(f=>f.Id).ToArray();
    public static void ApplyManual(IEnumerable<Fixture> scope,double beat,double limit,string[] palette){
        var pars=Order(scope);if(palette.Length==0)return;
        string a=palette[0],b=palette[1%palette.Length];
        for(int i=0;i<pars.Length;i++){
            var f=pars[i];double w=Weight(beat,i,pars.Length);
            f.SetColor(ShowTransition.BlendColor(a,b,.15+.35*w));
            // Deliberately constant dimmer: this is not a new physical strobe.
            f.Intensity=(int)Math.Round(Math.Clamp(limit,0,100)*.70);
        }
    }
    public static bool Selected(ConcertScore score,ConcertCue cue,MusicSettings cfg){
        if(!cfg.ParRibbonAuto||cue.Section!=MusicSection.Drop||cue.Energy<.55)return false;
        if(cue.Phrase==0||score.Cues[cue.Phrase-1].Section!=MusicSection.Drop)return false;
        int span=score.SectionSpan(cue.Phrase).First;
        return (cue.Phrase-span)%3==1;
    }
}
