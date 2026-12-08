namespace LogicSim.Models
{
    public class DFlipFlop : LogicComponent
    {
        private bool lastClockState = false;
        private bool storedState = false;

        public override void Evaluate()
        {
            if (Inputs.Count >= 2 && Outputs.Count >= 1)
            {
                bool d = Inputs[0].State;
                bool clk = Inputs[1].State;

                if (clk && !lastClockState)
                {
                    storedState = d;
                }

                lastClockState = clk;
                Outputs[0].State = storedState;
            }
        }
    }
}
