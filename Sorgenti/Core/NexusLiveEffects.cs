namespace PulseLight.Core;

// Monotonic, deterministic light-only effects. Transport and WPF rendering do not
// determine the phase: NEXUS network worker samples these patterns directly.
public static class NexusLiveEffects {
    public static bool IsFast(NexusPattern p)=>p is NexusPattern.StroboRele or NexusPattern.StroboAlternato or NexusPattern.StroboCoppie or
        NexusPattern.Raffica or NexusPattern.ScintillaRapida or NexusPattern.DoppioRimbalzo;
    public static byte Kitchen(NexusPattern pattern,long step) {
        int n=(int)(Math.Max(0,step)%60);
        byte mask=pattern switch {
            NexusPattern.Off=>0,
            // NEXUS 3.8.0 classic masks, adapted to the shared ESP clock.
            NexusPattern.NexusRadar=>(byte)(new byte[]{1,3,7,14,28,56,48,32,0}[n%9]),
            NexusPattern.NexusScacchiera=>(byte)(new byte[]{9,18,36,54,45,27}[n%6]),
            NexusPattern.NexusOrbita=>(byte)(new byte[]{7,14,28,56,49,35}[n%6]),
            NexusPattern.NexusScintille=>(byte)(new byte[]{5,10,17,34,40,20,0}[(n*5+3)%7]),
            NexusPattern.NexusRiempimento=>(byte)((1<<(n%7))-1),
            NexusPattern.NexusPariDispari=>(byte)(n%2==0?21:42),
            NexusPattern.NexusRespiro=>(byte)(new byte[]{0,12,30,63,30,12}[n%6]),
            NexusPattern.NexusDoppioGiro=>(byte)((1<<(n%6))|(1<<((n+3)%6))),
            NexusPattern.NexusKnightRider=>(byte)(1<<new int[]{0,1,2,3,4,5,4,3,2,1}[n%10]),
            NexusPattern.NexusEsplosione=>(byte)(new byte[]{12,18,33,33,18,12,0}[n%7]),
            NexusPattern.NexusBinario=>(byte)(n%64),
            NexusPattern.NexusHeartbeat=>(byte)(new byte[]{63,0,63,0,0,0,0,0}[n%8]),
            NexusPattern.NexusPolizia=>(byte)(n%2==0?21:42),
            NexusPattern.NexusCountdown=>(byte)(n%8<6? (63 ^ (63 >> (6-n%8))):n%8==6?63:0),
            NexusPattern.NexusMetronomo=>(byte)(n%4==0?63:0),
            NexusPattern.NexusTsunami=>(byte)(n%12<6?((1<<((n%12)+1))-1):(63>>((n%12)-5))),
            NexusPattern.NexusRave=>(byte)((((n*37+13)^(n*17+9))&63)|1),
            NexusPattern.NexusFiammaLenta=>(byte)(new byte[]{7,11,19,35,37,44,52}[n/4%7]),
            NexusPattern.NexusDna=>(byte)(new byte[]{33,18,12}[n%3]),
            NexusPattern.NexusSosMorse=>(byte)(new byte[]{63,0,63,0,63,0,63,63,0,63,63,0,63,63,0,63,0,63,0,63,0,0,0}[n%23]),
            NexusPattern.NexusDiscoteca=>(byte)(new byte[]{9,18,36,21,42,7,56,33,18,12}[n%10]),
            NexusPattern.NexusRaveParty=>(byte)(n%16<6?1<<(n%6):n%16<12?((n*19+5)&63):n%2==0?63:0),
            NexusPattern.NexusSinusoide=>(byte)((Math.Sin(n*.22)>0?3:0)|
                (Math.Sin(n*.22+2.1)>0?12:0)|(Math.Sin(n*.22+4.2)>0?48:0)),
            NexusPattern.All=>63,
            NexusPattern.StroboRele=>(byte)(n%2==0?63:0),
            NexusPattern.StroboAlternato=>(byte)(new byte[]{21,0,42,0}[n%4]),
            NexusPattern.StroboCoppie=>(byte)(new byte[]{3,0,12,0,48,0}[n%6]),
            NexusPattern.Raffica=>(byte)(n%12<8?(n%2==0?63:0):0),
            NexusPattern.ScintillaRapida=>(byte)(new byte[]{1,34,8,17,4,40,2,16,32,9,18,36}[(n*7)%12]),
            NexusPattern.DoppioRimbalzo=>(byte)((1<<(n%10<6?n%10:10-n%10))|(1<<(5-(n%10<6?n%10:10-n%10)))),
            NexusPattern.GiroSingolo=>(byte)(1<<(n%6)),
            NexusPattern.Rimbalzo=>(byte)(1<<(n%10<6?n%10:10-n%10)),
            NexusPattern.Onda=>(byte)(new byte[]{7,14,28,56,49,35}[n%6]),
            NexusPattern.ZigZag=>(byte)(new byte[]{1,32,2,16,4,8}[n%6]),
            NexusPattern.Triplette=>(byte)(new byte[]{7,56,28,35,14,49}[n%6]),
            NexusPattern.VorticeRapido=>(byte)(new byte[]{3,6,12,24,48,33}[n%6]),
            NexusPattern.Tunnel=>(byte)(new byte[]{33,51,63,30,12,0}[n%6]),
            NexusPattern.Diagonali=>(byte)(new byte[]{37,26,41,22,44,19}[n%6]),
            NexusPattern.BattitoDoppio=>(byte)(new byte[]{63,0,63,18,0,36}[n%6]),
            NexusPattern.FlashDrop=>(byte)(n%2==0?63:0),
            NexusPattern.Alternating=>(byte)(n%2==0?0x15:0x2a),
            NexusPattern.Cassoni=>(byte)(new byte[]{3,12,48}[n%3]),
            NexusPattern.Specchio=>(byte)(new byte[]{33,18,12}[n%3]),
            NexusPattern.Salita=>(byte)((1<<((n%6)+1))-1),
            NexusPattern.Discesa=>(byte)(63^((1<<(n%6))-1)),
            _=>(byte)(new byte[]{3,12,48,51,60,15}[n%6])
        };
        return (byte)(mask&0x3f);
    }
    // ESP-MOBILE CH1 switches its four lamps TOGETHER; no fake individual LEDs.
    public static byte Mobile(NexusPattern pattern,long step)=>pattern switch {
        NexusPattern.Off=>0,
        NexusPattern.All=>1,
        _=>(byte)((step&1)==0?1:0)
    };
}
