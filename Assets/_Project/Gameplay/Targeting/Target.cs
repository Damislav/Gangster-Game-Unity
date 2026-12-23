using MafiaSim.Core;

namespace Rossi.Gameplay
{
    /// <summary>Whatever the mouse or a job points at: an address, a soldier, a truck or a civilian. The default value points at nothing.</summary>
    public readonly struct Target
    {
        private readonly int id;                    // one more than the index, so an empty target needs no constructor

        /// <summary>What kind of thing this is.</summary>
        public readonly Aim Aim;
        /// <summary>Index of the address, soldier, truck or civilian, or -1.</summary>
        public int Who => id - 1;
        /// <summary>False when this points at nothing.</summary>
        public bool Any => id > 0;

        /// <summary>Point at something.</summary>
        public Target(Aim aim, int who) { Aim = aim; id = who + 1; }

        /// <summary>Whether two targets are the same thing.</summary>
        public bool Is(Target other) => id == other.id && (id == 0 || Aim == other.Aim);
        /// <summary>Whether this is a certain kind of thing.</summary>
        public bool Is(Aim aim) => Any && Aim == aim;
    }

    /// <summary>What would happen if the selected soldiers took a job against one target.</summary>
    internal readonly struct Prospect
    {
        /// <summary>Soldier who would lead, or -1.</summary>
        internal readonly int Leader;
        /// <summary>Chance of success in percent.</summary>
        internal readonly int Odds;
        /// <summary>First reason why it cannot be done.</summary>
        internal readonly Obstacle Obstacle;
        internal bool Possible => Leader >= 0 && Obstacle == Obstacle.None;

        internal Prospect(int leader, int odds, Obstacle obstacle) { Leader = leader; Odds = odds; Obstacle = obstacle; }
    }
}
