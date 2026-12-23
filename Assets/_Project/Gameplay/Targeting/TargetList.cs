using MafiaSim.Core;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Everything in the district a job could be aimed at, with the odds for the selected soldiers.
    /// The list is created once. A few entries are judged again each frame, so a long list costs nothing.
    /// </summary>
    internal sealed class TargetList
    {
        private const int Slices = 6;               // frames until every entry has been judged again

        private readonly LittleItaly city;
        private readonly Target[] targets;
        private readonly Prospect[] prospects;
        private int cursor;

        internal int Count => targets.Length;
        internal Target this[int i] => targets[i];
        /// <summary>Odds for the armed job. Entries that nobody can see have no leader.</summary>
        internal Prospect Prospect(int i) => prospects[i];

        internal TargetList(LittleItaly city)
        {
            this.city = city;
            var sim = city.Sim;
            bool jobs = sim.Jobs != null;
            int marks = sim.Marks?.Length ?? 0, people = jobs ? sim.Crew.Length : 0, trucks = jobs ? sim.Trucks.Length : 0, civilians = jobs ? sim.Residents?.Length ?? 0 : 0;
            targets = new Target[marks + people + trucks + civilians];
            prospects = new Prospect[targets.Length];
            int at = 0;
            for (int i = 0; i < marks; i++) targets[at++] = new Target(Aim.Address, i);
            for (int i = 0; i < people; i++) targets[at++] = new Target(Aim.Person, i);
            for (int i = 0; i < trucks; i++) targets[at++] = new Target(Aim.Truck, i);
            for (int i = 0; i < civilians; i++) targets[at++] = new Target(Aim.Resident, i);
        }

        /// <summary>Judge everything at once, after the job or the selection has changed.</summary>
        internal void Renew(JobKind kind)
        {
            for (int i = 0; i < targets.Length; i++) Judge(i, kind);
        }

        /// <summary>Judge the next part of the list.</summary>
        internal void Advance(JobKind kind)
        {
            if (targets.Length == 0) return;
            for (int n = targets.Length / Slices + 1; n > 0; n--) Judge(cursor = (cursor + 1) % targets.Length, kind);
        }

        private void Judge(int i, JobKind kind) => prospects[i] = city.Known(targets[i]) ? city.Judge(kind, targets[i]) : new Prospect(-1, 0, Obstacle.NobodyThere);

        /// <summary>
        /// Whether a job can be done anywhere in the district. Returns the number of possible targets. When there is none,
        /// the reason is the one that came closest to working: a missing gun says more than a closed shop.
        /// </summary>
        internal int Verdict(JobKind kind, out Obstacle reason)
        {
            int possible = 0, best = -1;
            reason = Obstacle.WrongPlace;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!city.Known(targets[i])) continue;
                var prospect = city.Judge(kind, targets[i]);
                if (prospect.Possible) { possible++; continue; }
                int rank = Rank(prospect.Obstacle);
                if (rank <= best) continue;
                best = rank;
                reason = prospect.Obstacle;
            }
            if (possible > 0) reason = Obstacle.None;
            return possible;
        }

        private static int Rank(Obstacle obstacle) => obstacle switch
        {
            Obstacle.Unavailable => 9,
            Obstacle.NeedsGun or Obstacle.NeedsBomb or Obstacle.NeedsPetrol or Obstacle.SoldOut or Obstacle.NeedsMoney or Obstacle.HoldingFire => 8,
            Obstacle.SomebodyElse => 7,
            Obstacle.NotAfraid => 6,
            Obstacle.NeedsCaptive => 5,
            Obstacle.WrongPlace => 0,
            _ => 2
        };
    }
}
