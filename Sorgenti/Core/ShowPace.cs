namespace PulseLight.Core;

// 2.2.4 - Velocita' degli effetti automatici.
// Tutti i pattern dei look (onde, inseguimenti, orbite) sono espressi in battiti: con cicli da 4, 8 o 16 battiti
// un effetto impiega molti secondi per ogni giro. Il moltiplicatore accorcia i cicli senza toccare i tempi dei cue,
// dei drop o dello strobo. EffectPace=100 riproduce esattamente il comportamento precedente.
public static class ShowPace
{
    public static double Factor(MusicSettings? cfg)=>cfg==null?1:Math.Clamp(cfg.EffectPace,50,300)/100.0;
    // Nei drop gli stessi look girano ancora piu in fretta (+25 %).
    public static double Factor(MusicSettings? cfg,MusicSection section)=>Factor(cfg)*(section==MusicSection.Drop?1.25:1);
}
