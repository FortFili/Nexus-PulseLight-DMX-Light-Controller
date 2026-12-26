namespace PulseLight.Core;

/// Only the board explicitly selected leaves the automatic lane.
public sealed class RelayOwnership {
    public bool Kitchen {get;set;}
    public bool Mobile {get;set;}
    public (byte,byte) Apply(byte kitchen,byte mobile,byte manualKitchen,byte manualMobile)=>
        ((byte)((Kitchen?manualKitchen:kitchen)&63),(byte)((Mobile?manualMobile:mobile)&1));
}
