using System;

namespace MafiaSim.Core
{
    /// <summary>Single source of game time for the city and all its inhabitants.</summary>
    public sealed class SimClock
    {
        private readonly double step;
        private double credit;

        /// <summary>Length of a fixed simulation step, in seconds.</summary>
        public float Step => (float)step;

        /// <summary>Elapsed simulation steps. Pausing never consumes a fraction of a step.</summary>
        public long Ticks { get; private set; }

        /// <summary>Current speed. Zero pauses the entire city.</summary>
        public int Speed { get; private set; } = 1;

        /// <summary>Elapsed simulation seconds, derived from integer ticks.</summary>
        public double Seconds => Ticks * step;

        /// <summary>Creates a clock at a fixed update frequency.</summary>
        public SimClock(int frequency)
        {
            if (frequency <= 0) throw new ArgumentOutOfRangeException(nameof(frequency));
            step = 1d / frequency;
        }

        /// <summary>Sets the requested strategy speed. Rejects unsupported rates.</summary>
        public void SetSpeed(int speed)
        {
            if (speed != 0 && speed != 1 && speed != 2 && speed != 4 && speed != 8)
                throw new ArgumentOutOfRangeException(nameof(speed));
            Speed = speed;
        }

        /// <summary>Pass a cached callback to avoid allocating delegates while stepping.</summary>
        public void Advance(double elapsed, Action tick)
        {
            if (elapsed < 0 || double.IsNaN(elapsed) || double.IsInfinity(elapsed))
                throw new ArgumentOutOfRangeException(nameof(elapsed));
            if (Speed == 0) return;
            credit += elapsed * Speed;
            while (Speed > 0 && credit + 1e-10 >= step)
            {
                credit -= step;
                Ticks++;
                tick();
            }
        }
    }
}
