using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Shows or hides the wounded, the dead and the prisoners.</summary>
    public sealed partial class LittleItaly
    {
        /// <summary>The district's sounds, for the bell of the ambulance.</summary>
        internal Breakwater.Soundstage Sound=>soundtrack;

        // Patients inside the ambulance or the ward are out of sight, and so is an arriving recruit.
        private bool Present(int i)
        {
            if(Sim.Emergency==null)return true;
            // The dead stay in the street until the stretcher bearers have carried them into the ambulance.
            bool visible=Sim.Wounds[i] is Trauma.None or Trauma.Bleeding || Sim.Crew[i].Condition==Condition.Active || Sim.OnStretcherOrGround(i);
            if(Sim.Crew[i].Condition==Condition.Held)visible=Sim.Cellar[i]<0;        // seen until the cellar door closes
            var model=models[i].gameObject;
            if(model.activeSelf!=visible)model.SetActive(visible);
            return visible;
        }
    }
}
