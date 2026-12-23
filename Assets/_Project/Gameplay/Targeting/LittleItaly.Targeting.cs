using MafiaSim.Core;
using Rossi.UI;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>The order of an order: a soldier, then a job, then a target. Or the target first, from the menu at the mouse.</summary>
    public sealed partial class LittleItaly
    {
        private const float OrderVolume = .16f;     // quieter than anything in the street
        private const float WitnessView = 26;       // metres of camera distance at which a face can be found in a crowd

        private TargetList targets;
        private bool chained;                       // Shift has just sent somebody, so the next portrait replaces the group

        /// <summary>A job is armed and the next click chooses its target.</summary>
        public bool Aiming { get; private set; }
        /// <summary>The armed job. Only meaningful while aiming.</summary>
        public JobKind ArmedJob { get; private set; }
        /// <summary>Everything the armed job could be aimed at.</summary>
        internal TargetList Targets => targets ??= new TargetList(this);
        /// <summary>What the job board and the red ring point at.</summary>
        internal Target Chosen => new(Aim, Aim == Aim.Address ? Mark : Who);

        // ---------------------------------------------------------------- arming
        /// <summary>Choose a job for the selected soldiers and start looking for its target. Refused with a reason when it cannot be done anywhere.</summary>
        internal bool Arm(JobKind kind)
        {
            if (Sim.Jobs == null) return false;
            if (Targets.Verdict(kind, out var reason) == 0)
            {
                Notify(CommandBoard.Reason(reason));
                return false;
            }
            Aiming = true;
            ArmedJob = kind;
            chained = false;
            Targets.Renew(kind);
            hud.Invalidate();
            return true;
        }

        /// <summary>Put the armed job away.</summary>
        internal void Disarm()
        {
            if (!Aiming) return;
            Aiming = chained = false;
            hud.Invalidate();
        }

        /// <summary>Send the selected soldiers on the armed job. It can stay armed to be given again.</summary>
        internal bool Send(Target target, bool keep)
        {
            if (!target.Any) { Notify("Choose one of the marked targets."); return false; }
            if (!Act(ArmedJob, target)) return false;
            chained = keep;
            if (keep) Targets.Renew(ArmedJob);
            else
            {
                // The order is given, so the picker leaves the screen. Shift keeps the group for more.
                Disarm();
                System.Array.Clear(selected, 0, selected.Length);
                hud.Field.CloseBar();
                hud.Invalidate();
            }
            return true;
        }

        /// <summary>Give a job to the selected soldiers at once. Says why when it is impossible.</summary>
        internal bool Act(JobKind kind, Target target)
        {
            var prospect = Judge(kind, target);
            if (!prospect.Possible) { Notify(CommandBoard.Reason(prospect.Obstacle)); return false; }
            var at = Spot(target);                  // people move as soon as the order is given
            Aimed(target);
            if (!GiveJob(kind)) return false;
            hud.Field.Confirm(at, hud.Field.Title(kind) + (prospect.Odds < 100 ? ", " + prospect.Odds + "%" : ""));
            soundtrack.Play(Breakwater.Soundstage.Cue.Deal, lens.transform.position, OrderVolume);
            return true;
        }

        // Remember the target for the job board, the address card and the red ring.
        private void Aimed(Target target)
        {
            switch (target.Aim)
            {
                case Aim.Person: ChoosePerson(target.Who); break;
                case Aim.Truck: ChooseTruck(target.Who); break;
                case Aim.Resident: ChooseResident(target.Who); break;
                default: Choose(target.Who); break;
            }
        }

        // ---------------------------------------------------------------- target first
        /// <summary>Open the small menu for a target. The position is in screen pixels.</summary>
        internal void Ask(Target target, Vector2 at)
        {
            if (Sim.Jobs == null || !target.Any) return;
            Aimed(target);
            hud.Field.OpenMenu(target, at);
        }

        /// <summary>Open the small menu beside a target that an alarm or a review tool points at.</summary>
        internal void Offer(int person, int truck, int mark)
        {
            var target = person >= 0 ? new Target(Aim.Person, person) : truck >= 0 ? new Target(Aim.Truck, truck) : mark >= 0 ? new Target(Aim.Address, mark) : default;
            if (!target.Any) return;
            var pixel = lens.WorldToScreenPoint(Spot(target) + Vector3.up * 1.7f);
            bool seen = pixel.z > 0 && pixel.x > 0 && pixel.x < Screen.width && pixel.y > 0 && pixel.y < Screen.height;
            Ask(target, seen ? (Vector2)pixel : new Vector2(Screen.width, Screen.height) * .5f);
        }

        /// <summary>Glide to a witness, or to the house where the witness sits, and ask what to do.</summary>
        internal void FindWitness(int resident)
        {
            var target = new Target(Aim.Resident, resident);
            var at = Spot(target);
            at.y = 0;
            if (OnMap) destination = at;
            else
            {
                LookAt(at);
                desiredDistance = Mathf.Min(desiredDistance, WitnessView);
            }
            if (Sim.Jobs == null) return;
            Aimed(target);
            hud.Field.OpenMenuPinned(target, new Vector2(Screen.width * .53f, Screen.height * .66f));      // beside the place where the camera arrives
        }

        // ---------------------------------------------------------------- questions
        /// <summary>First reason why a soldier cannot do a job to a target, or None.</summary>
        internal Obstacle Check(int member, JobKind kind, Target target) => target.Aim switch
        {
            Aim.Person => Sim.CheckPerson(member, kind, target.Who),
            Aim.Truck => kind == JobKind.Ambush ? Sim.CheckTruck(member, target.Who) : Obstacle.WrongPlace,
            Aim.Resident => Sim.CheckResident(member, kind, target.Who),
            _ => Sim.Check(member, kind, target.Who)
        };

        /// <summary>Chance of success against a target in percent.</summary>
        internal int Odds(int member, JobKind kind, int helpers, Target target) => target.Aim switch
        {
            Aim.Person => DistrictSimulation.Personal(kind) ? Sim.ChancePerson(member, kind, target.Who, helpers) : 0,
            Aim.Truck => Sim.ChanceTruck(member, helpers),
            Aim.Resident => DistrictSimulation.Civil(kind) ? Sim.ChanceResident(member, kind, target.Who, helpers) : 0,
            _ => Sim.Chance(member, kind, target.Who, helpers)
        };

        /// <summary>Who of the selected soldiers would lead a job against a target, with the odds or the reason against it.</summary>
        internal Prospect Judge(JobKind kind, Target target)
        {
            var best = new Prospect(-1, 0, Obstacle.Unavailable);
            if (!Defined(kind) || !target.Any) return best;
            int top = -1;
            for (int i = 0; i < selected.Length; i++)
            {
                if (!Willing(i)) continue;
                var obstacle = Check(i, kind, target);
                int odds = obstacle == Obstacle.WrongPlace ? 0 : Odds(i, kind, 0, target), score = odds + (obstacle == Obstacle.None ? 1000 : 0) + Leisure(i);
                if (score <= top) continue;
                top = score;
                best = new Prospect(i, odds, obstacle);
            }
            int helpers = best.Possible ? Helpers(kind) : 0;
            return helpers > 0 ? new Prospect(best.Leader, Odds(best.Leader, kind, helpers, target), best.Obstacle) : best;
        }

        /// <summary>Whether the player can know where a target is. Civilians count while they are in sight, witnesses always.</summary>
        internal bool Known(Target target) => target.Aim switch
        {
            Aim.Person => models[target.Who].gameObject.activeSelf,
            Aim.Truck => Sim.Trucks[target.Who].Load > 0,
            Aim.Resident => Witnessing(target.Who) || !OnMap && crowd && crowd.TryResident(target.Who, out _),
            _ => true
        };

        /// <summary>Whether a living civilian can testify against the family.</summary>
        internal bool Witnessing(int resident)
        {
            ref var person = ref Sim.Residents[resident];
            return person.Saw.Any && person.Saw.Family == 0 && person.Life != Life.Dead;
        }

        /// <summary>Point above a target where its label floats: over the head, over the truck or at the shop sign. On the map addresses use the middle of their ground.</summary>
        internal Vector3 Anchor(Target target)
        {
            switch (target.Aim)
            {
                case Aim.Person: return Feet(target.Who) + Vector3.up * (Lying(target.Who) ? .7f : HeadRoom);
                case Aim.Truck: return TruckAt(target.Who) + Vector3.up * 3;
                case Aim.Resident:
                    bool outside = crowd && crowd.TryResident(target.Who, out _);
                    return Spot(target) + Vector3.up * (outside ? HeadRoom : 3.2f);           // indoors the label hangs over the door
                default:
                    if (OnMap && territory) return Roof(target.Who);
                    if (target.Who >= fronts.Length) return shops[target.Who - fronts.Length].sign.position;
                    var front = fronts[target.Who];
                    return front.roof.activeSelf ? front.sign.position : front.door.position + Vector3.up * 3;
            }
        }

        private const float HeadRoom = 2.15f;       // metres from the shoes to just above the hat

        /// <summary>Move the camera to a target without leaving God mode.</summary>
        internal void Glide(Target target)
        {
            var at = Spot(target);
            at.y = 0;
            if (OnMap) destination = at;
            else LookAt(at);
        }

        /// <summary>Whether the simulation knows a job. Jobs without a tuning asset do not exist yet.</summary>
        internal bool Defined(JobKind kind) => Sim.Jobs != null && (int)kind < Sim.Jobs.Jobs.Length && Sim.Jobs.Jobs[(int)kind].Ticks > 0;

        /// <summary>Street position of a target: the feet of a person, or the door of an address.</summary>
        internal Vector3 Spot(Target target)
        {
            switch (target.Aim)
            {
                case Aim.Person: return Feet(target.Who);
                case Aim.Truck: return TruckAt(target.Who);
                case Aim.Resident:
                    if (crowd && crowd.TryResident(target.Who, out var body)) return body;
                    var house = Sim.Residents[target.Who].Location;
                    return new Vector3(house.X, Pavement(house.X, house.Z), house.Z);
                default: return target.Who < fronts.Length ? fronts[target.Who].door.position : shops[target.Who - fronts.Length].door.position;
            }
        }
    }
}
