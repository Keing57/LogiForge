using System.Collections.Generic;

namespace LogicSim.Models
{
    public class CircuitData
    {
        public List<ComponentData> Components { get; set; } = new List<ComponentData>();
        public List<WireData> Wires { get; set; } = new List<WireData>();
    }

    public class ComponentData
    {
        public string Type { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public bool IsOn { get; set; }
    }

    public class WireData
    {
        public int SourceComponentIndex { get; set; }
        public int SourcePinIndex { get; set; }
        public int TargetComponentIndex { get; set; }
        public int TargetPinIndex { get; set; }
    }
}
