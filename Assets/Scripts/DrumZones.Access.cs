using System.Collections.Generic;

// Parte extra de DrumZones: expone las zonas de solo lectura.
public partial class DrumZones
{
    public IReadOnlyList<Zone> Zones
    {
        get { return zones; }
    }
}
