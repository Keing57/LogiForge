using System;

namespace LogicSim.Models
{
    public class Clock : LogicComponent
    {
        private DateTime lastToggle = DateTime.Now;
        private bool state = false;

        public override void Evaluate()
        {
            if (Outputs.Count > 0)
            {
                if ((DateTime.Now - lastToggle).TotalMilliseconds >= 500)
                {
                    state = !state;
                    lastToggle = DateTime.Now;
                }
                Outputs[0].State = state;
            }
        }
    }
}
