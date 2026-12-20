using System;
using System.Collections.Generic;
using Breakwater;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Stages the sit-down inside the trattoria: who sits at the table, who stands behind them and how the camera frames it.
    /// Positions are local to this object, which stands on the doorstep of the restaurant and faces inward.
    /// </summary>
    public sealed class SitDownScene : MonoBehaviour
    {
        /// <summary>One person at the meeting.</summary>
        [Serializable]
        public struct Guest
        {
            [Tooltip("Floor position in metres.")] public Vector3 position;
            [Tooltip("Facing in degrees. Zero looks into the restaurant.")] public float facing;
            [Tooltip("Character look from the portrait set."), Range(0, 14)] public int look;
            [Tooltip("Sits on a chair. Clear for a bodyguard.")] public bool seated;
            [Tooltip("Rival family this person belongs to. Zero is present at every meeting.")] public int family;
        }

        /// <summary>One camera position for the conversation.</summary>
        [Serializable]
        public struct Shot
        {
            [Tooltip("Name for your own reference.")] public string name;
            [Tooltip("Point the camera looks at.")] public Vector3 target;
            [Tooltip("Camera heading in degrees.")] public float yaw;
            [Tooltip("Downward angle in degrees.")] public float tilt;
            [Tooltip("Distance to the target in metres."), Min(.5f)] public float distance;
            [Tooltip("Vertical field of view in degrees."), Range(15, 70)] public float lens;
        }

        [SerializeField, Tooltip("Everyone who can appear at the table.")] private Guest[] guests = { };
        [SerializeField, Tooltip("Camera positions. Tab moves to the next one.")] private Shot[] shots = { };
        [SerializeField, Tooltip("Lamp above the table. Lit only during a meeting.")] private Light tableLamp;
        [SerializeField, Tooltip("Lamp strength in candela at exposure zero. Follows the camera exposure, so faces read at any hour."), Min(0)] private float lampStrength = 1.7f;
        [SerializeField, Tooltip("Height of the chair seat in metres.")] private float seatHeight = .475f;

        [SerializeField, Tooltip("Soldiers closer than this to the table step out of the picture during a meeting.")] private float privacy = 9;

        private readonly List<Renderer> sentOut = new();
        private Pedestrian[] cast;
        private int shot, family;

        /// <summary>Whether a meeting is on screen.</summary>
        public bool Playing { get; private set; }

        /// <summary>Camera position in use.</summary>
        public Shot Current => shots[shot];

        /// <summary>World position the camera looks at.</summary>
        public Vector3 Target => transform.TransformPoint(Current.target);

        /// <summary>World heading of the camera in degrees.</summary>
        public float Heading => transform.eulerAngles.y + Current.yaw;

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(Guest[] people, Shot[] views, Light lamp)
        {
            guests = people;
            shots = views;
            tableLamp = lamp;
        }

        internal void Open(LittleItaly city, Workshop art, Wardrobe wardrobe)
        {
            cast = new Pedestrian[guests.Length];
            for (int i = 0; i < cast.Length; i++)
            {
                var guest = guests[i];
                cast[i] = new Pedestrian(transform, city.charter, i * 6, art, wardrobe, guest.look, true);
                cast[i].Root.SetLocalPositionAndRotation(guest.position, Quaternion.Euler(0, guest.facing, 0));
                if (guest.seated) cast[i].Sit(seatHeight);
            }
            End();
        }

        private void OnDestroy()
        {
            if (cast == null) return;
            foreach (var person in cast) person.Dispose();
        }

        /// <summary>Bring everyone to the table and start on the first camera.</summary>
        public void Begin(float exposure, Transform[] crew)
        {
            SendOut(crew);
            Playing = true;
            shot = 0;
            tableLamp.enabled = true;
            tableLamp.intensity = lampStrength * Mathf.Pow(2, exposure);
            Seat();
        }

        /// <summary>Clear the table.</summary>
        public void End()
        {
            foreach (var part in sentOut) if (part) part.forceRenderingOff = false;
            sentOut.Clear();
            Playing = false;
            tableLamp.enabled = false;
            foreach (var person in cast) person.Root.gameObject.SetActive(false);
        }

        // The simulation keeps its soldiers at their posts. Only their pictures leave the room.
        private void SendOut(Transform[] crew)
        {
            foreach (var soldier in crew)
            {
                if (!soldier || Vector3.Distance(soldier.position, transform.position) > privacy) continue;
                foreach (var part in soldier.GetComponentsInChildren<Renderer>())
                {
                    if (part.forceRenderingOff) continue;
                    part.forceRenderingOff = true;
                    sentOut.Add(part);
                }
            }
        }

        /// <summary>Cut to the next camera.</summary>
        public void NextShot() => shot = (shot + 1) % shots.Length;

        /// <summary>Choose which rival sits opposite.</summary>
        public void Face(int rival)
        {
            family = rival;
            if (Playing) Seat();
        }

        private void Seat()
        {
            for (int i = 0; i < cast.Length; i++)
                cast[i].Root.gameObject.SetActive(guests[i].family == 0 || guests[i].family == family);
        }
    }
}
