using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Wheels and lamps of one street vehicle. Used by freight, traffic, police and the ambulance.</summary>
    public sealed class Motor : MonoBehaviour
    {
        [SerializeField, Tooltip("Front wheels first, then rear wheels.")] private Transform[] wheels;
        [SerializeField, Tooltip("Tyre radius in metres."), Min(.1f)] private float radius = .375f;
        [SerializeField, Tooltip("Distance between bumpers in metres."), Min(1)] private float length = 4.7f;
        [SerializeField, Tooltip("Headlamp cones that switch on at dusk.")] private Light[] headlamps;
        [SerializeField, Tooltip("Rotating or flashing emergency lamp. Optional.")] private Light beacon;

        private float spin, steer;

        /// <summary>Distance between bumpers in metres.</summary>
        public float Length => length;

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(Transform[] rims, float metres, Light[] front, Light emergency)
        {
            wheels = rims; length = metres; headlamps = front; beacon = emergency;
        }

        /// <summary>Roll the wheels along the ground and turn the front pair.</summary>
        public void Roll(float metres, float steering, float dt)
        {
            spin = Mathf.Repeat(spin + metres / radius * Mathf.Rad2Deg, 360);
            steer = Mathf.Lerp(steer, steering, 1 - Mathf.Exp(-dt * 8));
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(spin, i < 2 ? steer : 0, 0);
        }

        /// <summary>Switch the headlamp cones.</summary>
        public void Lights(bool on)
        {
            foreach (var lamp in headlamps)
                if (lamp.enabled != on) lamp.enabled = on;
        }

        /// <summary>
        /// Flash the emergency lamp while a call is active. With <paramref name="alternate"/> the two headlamps flash in turn as well,
        /// so the vehicle reads as an emergency from every side, by day and by night.
        /// </summary>
        public void Emergency(bool on, float time, bool alternate = false)
        {
            float phase = Mathf.Repeat(time * 2.2f, 1);
            if (beacon) beacon.enabled = on && phase < .5f;
            if (!on || !alternate) return;
            for (int i = 0; i < headlamps.Length; i++)
            {
                bool lit = (phase < .5f) == (i % 2 == 0);
                if (headlamps[i].enabled != lit) headlamps[i].enabled = lit;
            }
        }
    }
}
