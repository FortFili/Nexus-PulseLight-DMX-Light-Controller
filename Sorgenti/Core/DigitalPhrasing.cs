namespace PulseLight.Core;

/// Only colour and dimmer animation can coast through missing beats. The shutter,
/// relay and fog gates always use the original audio, never the interpolated beat.
public sealed class DigitalPhrasing {
    double last=-1, period=.5, energy, bass, beatStart;
    long lastCount;
    int parts, index, subdivision, bar, phrase;
    string style="";
    MusicSection section;
    PulseMotif motif;
    public long Beats {get;private set;}
    public void Reset(){last=-1;Beats=0;lastCount=0;index=subdivision=bar=phrase=0;period=.5;section=MusicSection.Listening;}
    public PulseStep Next(DigitalMusicFrame input,double now,string name,int pace){
        if(now<last||now-last>.60||input.Beats<lastCount||name!=style)Reset();
        if(input.Quiet||input.Energy<.045){
            if(last>=0&&now-last>.45)Reset();
            return new(now,now+.1,PulseMotif.Breath,index,0,false,false);
        }
        style=name;
        bool first=last<0;
        double dt=first?0:now-last;
        double gain=first?1:1-Math.Exp(-dt/.42);
        energy+=(input.Energy-energy)*gain;
        bass+=(input.Bass-bass)*gain;
        double measured=input.Tempo>0?60/Math.Clamp(input.Tempo,65,200):.5;
        bool onset=input.Beats!=lastCount&&input.LastBeatAt>=0&&now-input.LastBeatAt is >=0 and <.20;
        if(first){
            beatStart=onset?input.LastBeatAt:now;
            period=measured;
        }else if(onset){
            // Correct phase near the predicted downbeat without counting it twice.
            double shift=input.LastBeatAt-beatStart;
            if(shift>=period*.65)beatStart=input.LastBeatAt-period;
            else if(Math.Abs(shift)<period*.20)beatStart+=shift*.40;
        }
        bool newBeat=!first&&now-beatStart>=period-1e-6;
        if(newBeat){
            beatStart+=period;
            index+=parts-subdivision;
            subdivision=0;Beats++;
            period+=.35*(measured-period);
        }
        if(first||newBeat&&Beats%4==0){
            var previous=section;
            bool drop=energy>=(previous==MusicSection.Drop?.58:.70)&&bass>=(previous==MusicSection.Drop?.40:.53);
            section=drop?MusicSection.Drop:energy<.29?MusicSection.Break:MusicSection.Groove;
            if(section!=previous){bar=0;if(drop)phrase++;}
            else bar++;
            var character=name switch {
                "Techno" or "Festival"=>MusicalCharacter.Electronic,
                "Breakbeat"=>MusicalCharacter.Groove,
                "Trance" or "Melodico"=>MusicalCharacter.Melodic,
                _=>MusicalCharacter.Mixed
            };
            var choice=PulseArrangement.Choose(character,section,bar,phrase,energy);
            if(!first&&choice==motif)choice=PulseArrangement.Choose(character,section,bar+1,phrase,energy);
            motif=name=="Minimal"?PulseMotif.Solo:SongLighting.GroupMotif(choice);
            int units=section==MusicSection.Break?1:name is "Minimal" or "Melodico"?2:
                drop||name is "Techno" or "Breakbeat" or "Festival"?4:3;
            parts=Math.Clamp((int)Math.Round(units*pace/200.0,MidpointRounding.AwayFromZero),
                1,Math.Max(1,(int)Math.Floor(period/.10)));
        }
        last=now;lastCount=input.Beats;
        double length=period/parts;
        int slot=Math.Clamp((int)((now-beatStart+1e-6)/length),subdivision,parts-1);
        index+=slot-subdivision;subdivision=slot;
        double start=beatStart+slot*length;
        bool accent=input.Kick>.45||input.Snare>.45||input.Impact||
            input.LastImpactAt>=0&&now-input.LastImpactAt is >=0 and <.09;
        return new(start,start+length,motif,index,.65*energy+.35*input.Energy,accent,false){Ensemble=name!="Minimal"};
    }
}
