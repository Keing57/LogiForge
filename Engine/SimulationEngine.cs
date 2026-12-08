using System.Collections.Generic;
using LogicSim.Models;

namespace LogicSim.Engine
{
    public class SimulationEngine
    {
        public List<LogicComponent> Components { get; set; } = new List<LogicComponent>();
        public List<Wire> Wires { get; set; } = new List<Wire>();

        public void Update()
        {
            for (int i = 0; i < 100; i++)
            {
                bool changed = false;

                foreach (var wire in Wires)
                {
                    bool oldState = wire.Target.State;
                    wire.Propagate();
                    if (wire.Target.State != oldState)
                    {
                        changed = true;
                    }
                }

                foreach (var component in Components)
                {
                    bool[] oldStates = new bool[component.Outputs.Count];
                    for (int j = 0; j < component.Outputs.Count; j++)
                    {
                        oldStates[j] = component.Outputs[j].State;
                    }

                    component.Evaluate();

                    for (int j = 0; j < component.Outputs.Count; j++)
                    {
                        if (component.Outputs[j].State != oldStates[j])
                        {
                            changed = true;
                        }
                    }
                }

                if (!changed)
                {
                    break;
                }
            }
        }
    }
}
