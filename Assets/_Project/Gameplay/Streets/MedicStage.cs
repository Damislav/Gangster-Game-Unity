using Breakwater;
using MafiaSim.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// The end of a bad evening on the street: two stretcher bearers in white coats walk from the ambulance to the body,
    /// lift it, carry it to the rear doors, and a chalk outline stays where a dead person lay. Reads the simulation only.
    /// Every step is planned in the simulation (Casualty.Reached, Raised, Stowed), so the scene looks the same at every game speed.
    /// </summary>
    public sealed class MedicStage : MonoBehaviour
    {
        [Header("Bearers"), SerializeField, Tooltip("Colour of the white coats.")] private Color coat = new Color(.86f, .86f, .83f);
        [SerializeField, Tooltip("Metres between the two bearers' hands, the length of the stretcher."), Range(1.8f, 2.6f)] private float stretcherLength = 2.2f;
        [SerializeField, Tooltip("Height of the stretcher canvas while carried, in metres."), Range(.5f, 1)] private float carryHeight = .78f;
        [Header("Chalk outlines"), SerializeField, Tooltip("Outlines kept at once. The oldest is drawn over first."), Range(4, 64)] private int outlines = 16;
        [SerializeField, Tooltip("Seconds an outline stays on the pavement before it is gone."), Min(30)] private float outlineSeconds = 900;
        [SerializeField, Tooltip("Seconds of the slow fade at the end."), Min(1)] private float fadeSeconds = 300;
        [SerializeField, Tooltip("Width and length of the outline in metres. A person is about 1.8 m.")] private Vector2 outlineSize = new Vector2(1.15f, 1.85f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseColorMap");
        private const float Depth = .5f;            // thickness of the decal projection box
        private const float Rest = .14f;            // height of the canvas on the ground
        private const float Hold = .55f;            // metres between the body and a stretcher set down beside it
        private const float CarOffset = .7f;        // metres the stretcher slides into the car

        private LittleItaly city;
        private StreetView view;
        private Pedestrian[] bearers;
        private Vector3[] bearerAt;
        private Transform stretcher;
        private DecalProjector[] chalk;
        private float[] drawn;
        private int nextChalk;
        private Material chalkMaterial;
        private Texture2D chalkTexture;
        private readonly Vector3[] seenChest = new Vector3[32];
        private readonly Vector3[] seenHead = new Vector3[32];
        private readonly bool[] seen = new bool[32];
        private readonly int[] stamped = new int[32];
        private float shownTick;
        private int working = -1;                   // casualty the bearers are busy with

        internal void Open(LittleItaly director, Workshop art, Wardrobe wardrobe)
        {
            city = director;
            if (city.Sim.Emergency == null) return;
            view = new StreetView(director);
            stretcher = BuildStretcher(art);
            BuildBearers(art, wardrobe);
            BuildChalk(art);
        }

        private void OnDestroy()
        {
            if (bearers != null) foreach (var bearer in bearers) bearer?.Dispose();
            if (chalkMaterial) Destroy(chalkMaterial);
            if (chalkTexture) Destroy(chalkTexture);
        }

        // ---------------------------------------------------------------- props
        private Transform BuildStretcher(Workshop art)
        {
            var batch = art.Group(transform, "Stretcher");
            float half = stretcherLength * .5f;
            var canvas = art.Paint(0xc9c1a6, .2f, map: "Tweed");
            var wood = art.Paint(0x6b4a2c, .35f);
            batch.Box(canvas, new Vector3(0, 0, 0), new Vector3(.56f, .015f, stretcherLength - .45f));
            batch.Tube(wood, new Vector3(-.29f, 0, -half), new Vector3(-.29f, 0, half), .02f, 8);
            batch.Tube(wood, new Vector3(.29f, 0, -half), new Vector3(.29f, 0, half), .02f, 8);
            batch.Finish(false);
            batch.root.gameObject.SetActive(false);
            return batch.root;
        }

        private void BuildBearers(Workshop art, Wardrobe wardrobe)
        {
            if (!city.charter || !city.charter.puppet) return;
            bearers = new Pedestrian[2];
            bearerAt = new Vector3[2];
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < 2; i++)
            {
                bearers[i] = new Pedestrian(transform, city.charter, 900 + i, art, wardrobe, i == 0 ? 1 : 3);
                bearers[i].Root.name = "Stretcher bearer " + (i + 1);
                WhiteCoat(bearers[i].Root, block);
                bearers[i].Root.gameObject.SetActive(false);
            }
        }

        // The tailor has no medic look, so the woollen suit becomes plain white cotton. Skin and hair keep their colours.
        private void WhiteCoat(Transform root, MaterialPropertyBlock block)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    if (!materials[m] || !materials[m].HasProperty(BaseColor) || !IsWool(materials[m].GetColor(BaseColor))) continue;
                    renderer.GetPropertyBlock(block, m);
                    block.SetColor(BaseColor, coat.linear);
                    block.SetTexture(BaseMap, Texture2D.whiteTexture);
                    renderer.SetPropertyBlock(block, m);
                }
            }
        }

        // The tailor dyes suits with one of the charter's wool colours, darker or up to twice as bright.
        private bool IsWool(Color colour)
        {
            foreach (var dye in city.charter.wool)
            {
                var wool = dye.linear;
                float share = colour.g / Mathf.Max(.01f, wool.g);
                if (share < 2.2f && Mathf.Abs(colour.r - wool.r * share) + Mathf.Abs(colour.b - wool.b * share) < .035f * Mathf.Max(1, share) && !(colour.r == 1 && colour.g == 1 && colour.b == 1)) return true;
            }
            return false;
        }

        private void BuildChalk(Workshop art)
        {
            var template = city.blood ? city.blood.Template : null;
            if (!template) return;
            chalkTexture = ChalkFigure.Draw();
            chalkMaterial = new Material(template.material) { name = "Chalk outline" };
            chalkMaterial.SetTexture("_BaseColorMap", chalkTexture);
            chalkMaterial.SetColor("_BaseColor", Color.white);
            // Chalk is dry dust: no relief and no gloss from the blood material.
            if (chalkMaterial.HasProperty("_NormalMap")) chalkMaterial.SetTexture("_NormalMap", null);
            chalkMaterial.DisableKeyword("_NORMALMAP");
            if (chalkMaterial.HasProperty("_MaskMap")) chalkMaterial.SetTexture("_MaskMap", null);
            chalkMaterial.DisableKeyword("_MASKMAP");
            if (chalkMaterial.HasProperty("_Smoothness")) chalkMaterial.SetFloat("_Smoothness", .05f);
            chalk = new DecalProjector[outlines];
            drawn = new float[outlines];
            for (int i = 0; i < outlines; i++)
            {
                chalk[i] = Instantiate(template, transform);
                chalk[i].name = "Chalk outline " + i;
                chalk[i].material = chalkMaterial;
                chalk[i].uvScale = Vector2.one;
                chalk[i].uvBias = Vector2.zero;
                chalk[i].size = new Vector3(outlineSize.x, outlineSize.y, Depth);
                chalk[i].pivot = new Vector3(0, 0, Depth * .5f);
                chalk[i].gameObject.SetActive(false);
            }
        }

        // ---------------------------------------------------------------- every frame
        internal void Draw(float dt)
        {
            if (view == null) return;
            var sim = city.Sim;
            view.Advance();
            shownTick = (float)(view.Shown * sim.Rules.Frequency);
            Remember(sim);
            Outlines(sim);
            Stretcher(sim);
        }

        // Where each body lies and where its head points, taken while it still lies there, for the outline.
        private void Remember(DistrictSimulation sim)
        {
            for (int i = 0; i < sim.Casualties.Length; i++)
            {
                var body = sim.Casualties[i];
                if (body.Stage == CasualtyStage.Lying || body.Stage == CasualtyStage.Loading && shownTick < body.Raised)
                {
                    if (!city.TryBody(body.Kind, body.Who, out var chest, out var head)) continue;
                    seenChest[i] = chest;
                    seenHead[i] = head;
                    seen[i] = true;
                }
                else if (body.Stage == CasualtyStage.None) seen[i] = false;
            }
        }

        private void Outlines(DistrictSimulation sim)
        {
            for (int i = 0; i < sim.Casualties.Length; i++)
            {
                var body = sim.Casualties[i];
                if (!body.Dead || body.Lifted == 0 || stamped[i] == body.Lifted || shownTick < body.Lifted) continue;
                stamped[i] = body.Lifted;
                Stamp(i, body);
            }
            if (chalk == null) return;
            float now = Time.time;
            for (int i = 0; i < chalk.Length; i++)
            {
                if (!chalk[i].gameObject.activeSelf) continue;
                float left = outlineSeconds - (now - drawn[i]);
                chalk[i].fadeFactor = Mathf.Clamp01(left / fadeSeconds);
                if (left <= 0) chalk[i].gameObject.SetActive(false);
            }
        }

        // A chalk line round the body, in the same place and the same direction, lying flat on the ground.
        private void Stamp(int slot, in Casualty body)
        {
            if (chalk == null) return;
            var chest = seen[slot] ? seenChest[slot] : new Vector3(body.Where.X, 0, body.Where.Z);
            var head = seen[slot] ? seenHead[slot] : Quaternion.Euler(0, body.Who * 47 % 360, 0) * Vector3.forward;
            head.y = 0;
            if (head.sqrMagnitude < .01f) head = Vector3.forward;
            head.Normalize();
            // The texture's middle is the waist, a little toward the feet from the chest.
            var middle = new Vector3(chest.x, chest.y, chest.z) - head * .22f;
            int i = nextChalk = (nextChalk + 1) % chalk.Length;
            chalk[i].transform.SetPositionAndRotation(middle + Vector3.up * Depth * .5f, Quaternion.LookRotation(Vector3.down, head));
            chalk[i].fadeFactor = 1;
            drawn[i] = Time.time;
            chalk[i].gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- the stretcher
        private void Stretcher(DistrictSimulation sim)
        {
            int patient = sim.Ambulance.State == CallState.Working ? sim.Ambulance.Target : -1;
            if (patient != working && patient >= 0 && city.Sound != null)
                city.Sound.Play(Soundstage.Cue.Bell, city.services ? city.services.AmbulanceCar.position : Vector3.zero, .55f);
            working = patient;
            Vector3 center = default, forward = Vector3.forward;
            bool busy = patient >= 0 && Pose(sim, patient, shownTick, out center, out forward, out _);
            stretcher.gameObject.SetActive(busy);
            for (int b = 0; bearers != null && b < bearers.Length; b++)
                if (bearers[b].Root.gameObject.activeSelf != busy) bearers[b].Root.gameObject.SetActive(busy);
            if (!busy) return;
            stretcher.SetPositionAndRotation(center, Quaternion.LookRotation(forward));
            Walk(center, forward);
        }

        // The front bearer holds the head end, the rear bearer the foot end. Both look along the stretcher.
        private void Walk(Vector3 center, Vector3 forward)
        {
            if (bearers == null) return;
            for (int b = 0; b < bearers.Length; b++)
            {
                var at = center + forward * ((b == 0 ? 1 : -1) * (stretcherLength * .5f + .15f));
                at.y = Ground(at);
                var moved = at - bearerAt[b];
                moved.y = 0;
                if (moved.sqrMagnitude > 9) moved = Vector3.zero;       // the first frame of a new job
                bearerAt[b] = at;
                bearers[b].Root.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
                bearers[b].Animate(moved, view, true);
            }
        }

        // Pavements lie a step above the roadway of every avenue and cross street.
        private float Ground(Vector3 at)
        {
            var plan = view.Plan;
            float x = Mathf.Abs(at.x - Mathf.Round(at.x / plan.grid.x) * plan.grid.x), z = Mathf.Abs(at.z - Mathf.Round(at.z / plan.grid.y) * plan.grid.y);
            return Mathf.Min(x, z) > plan.kerb ? plan.kerbHeight : 0;
        }

        /// <summary>
        /// Where the body of a soldier (Aim.Person) or civilian (Aim.Resident) is while the bearers carry it: the middle of the
        /// stretcher canvas and a rotation whose forward points to the head. True from the lift until it is inside the ambulance.
        /// </summary>
        internal bool TryCarry(Aim kind, int who, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (view == null) return false;
            var sim = city.Sim;
            int patient = sim.Ambulance.State == CallState.Working ? sim.Ambulance.Target : -1;
            if (patient < 0) return false;
            var body = sim.Casualties[patient];
            if (body.Kind != kind || body.Who != who || shownTick < body.Raised) return false;
            if (!Pose(sim, patient, shownTick, out var center, out var forward, out bool inside) || inside) return false;
            position = center + Vector3.up * .03f;
            rotation = Quaternion.LookRotation(forward);
            return true;
        }

        // The whole stretcher trip as a function of time, from the plan in the simulation:
        // out of the rear doors, round the car, down beside the body, the lift, back to the doors, and in.
        private bool Pose(DistrictSimulation sim, int slot, float tick, out Vector3 center, out Vector3 forward, out bool inside)
        {
            var body = sim.Casualties[slot];
            center = default;
            forward = Vector3.forward;
            inside = false;
            if (body.Stage != CasualtyStage.Loading || body.Reached == 0) return false;
            float opened = body.Reached - body.Walk, start = opened - sim.Emergency.StretcherTicks * .25f, back = body.Raised + body.Walk * DistrictSimulation.CarryShare;
            if (tick < start || tick >= body.Stowed) return false;
            var car = new Vector3(sim.Ambulance.Location.X, 0, sim.Ambulance.Location.Z);
            Lay(slot, body, car, out var into, out var head);
            var hidden = way[0] + into * (stretcherLength * .5f + CarOffset);
            float height = carryHeight;
            if (tick < opened)
            {
                float u = Mathf.InverseLerp(start, opened, tick);
                center = Vector3.Lerp(hidden, way[0], u);
                forward = into;
                inside = u < .3f;
            }
            else if (tick < body.Reached)
            {
                float u = Mathf.InverseLerp(opened, body.Reached, tick);
                center = Along(u, out var going);
                forward = u < .5f ? Turn(-into, going, u * 5) : Turn(going, head, (u - .8f) * 5);
                // The stretcher leaves the car foot end first, so the bearers simply turn round at the doors.
                if (u < .05f) forward = Turn(into, -into, u * 20);
            }
            else if (tick < body.Raised)
            {
                center = way[count - 1];
                height = Mathf.Lerp(carryHeight, Rest, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(body.Reached, body.Raised, tick) * 2));
                forward = head;
            }
            else if (tick < back)
            {
                float u = Mathf.InverseLerp(body.Raised, back, tick);
                height = Mathf.Lerp(Rest, carryHeight, Mathf.SmoothStep(0, 1, u * 6));
                float walked = Mathf.InverseLerp(.1f, 1, u);
                center = Along(1 - walked, out var going);
                forward = walked < .5f ? Turn(head, -going, walked * 5) : Turn(-going, into, (walked - .9f) * 10);
            }
            else
            {
                float u = Mathf.InverseLerp(back, body.Stowed, tick);
                center = Vector3.Lerp(way[0], hidden, u);
                forward = into;
                inside = u > .7f;
            }
            center.y = Ground(center) + height;
            return true;
        }

        private readonly Vector3[] way = new Vector3[4];        // from the rear doors to the place beside the body
        private int count;

        // Plan the walk. When the car stands between the doors and the body, the bearers go round its side.
        private void Lay(int slot, in Casualty body, Vector3 car, out Vector3 into, out Vector3 head)
        {
            var doors = new Vector3(body.Doors.X, 0, body.Doors.Z);
            var lying = seen[slot] ? seenChest[slot] : new Vector3(body.Where.X, 0, body.Where.Z);
            lying.y = 0;
            head = seen[slot] ? seenHead[slot] : Vector3.forward;
            head.y = 0;
            head = head.sqrMagnitude > .01f ? head.normalized : Vector3.forward;
            into = car - doors;
            into = into.sqrMagnitude > .01f ? into.normalized : Vector3.forward;
            var across = Vector3.Cross(Vector3.up, head);
            var beside = lying + across * (Vector3.Dot(doors - lying, across) >= 0 ? Hold : -Hold) - head * .2f;
            var right = Vector3.Cross(Vector3.up, into);
            float lateral = Vector3.Dot(beside - car, right);
            count = 0;
            way[count++] = doors;
            if (Vector3.Dot(beside - doors, into) > 0)
            {
                var side = right * (lateral < -.5f ? -CarSide : CarSide);
                way[count++] = doors + side;
                float front = Mathf.Min(Vector3.Dot(beside - doors, into), Vector3.Distance(doors, car) * 2);
                if (Mathf.Abs(lateral) < CarSide) way[count++] = doors + side + into * front;
            }
            way[count++] = beside;
        }

        private const float CarSide = 1.7f;         // metres from the middle of the car to somebody walking past it

        // Point on the walk and the direction there. The direction looks a little ahead and back, so corners are round.
        private Vector3 Along(float u, out Vector3 going)
        {
            going = At(Mathf.Min(1, u + .06f)) - At(Mathf.Max(0, u - .06f));
            going.y = 0;
            going = going.sqrMagnitude > 1e-5f ? going.normalized : Vector3.forward;
            return At(u);
        }

        private Vector3 At(float u)
        {
            float total = 0;
            for (int i = 1; i < count; i++) total += Vector3.Distance(way[i - 1], way[i]);
            float left = u * total;
            for (int i = 1; i < count; i++)
            {
                float leg = Vector3.Distance(way[i - 1], way[i]);
                if (left <= leg && leg > 0) return Vector3.Lerp(way[i - 1], way[i], left / leg);
                left -= leg;
            }
            return way[count - 1];
        }

        // Turn on the flat, never over the top, even between opposite directions.
        private static Vector3 Turn(Vector3 from, Vector3 to, float share) =>
            Quaternion.Euler(0, Mathf.LerpAngle(0, Vector3.SignedAngle(from, to, Vector3.up), Mathf.Clamp01(share)), 0) * from;
    }

    /// <summary>A hand-drawn chalk outline of a fallen person, made in code: white strokes with a grainy, broken edge.</summary>
    internal static class ChalkFigure
    {
        private const int Width = 160, Height = 256;
        private const float Metres = 1.85f;         // texture height in metres; the width is 1.15 m
        private const float Stroke = .022f;         // half width of the chalk line in metres

        // One sprawled body seen from above, waist at the origin, head toward +y. Metres.
        private static readonly Vector2[] Body =
        {
            new Vector2(.07f, .58f), new Vector2(.2f, .52f), new Vector2(.42f, .7f), new Vector2(.5f, .66f), new Vector2(.24f, .4f),
            new Vector2(.19f, .12f), new Vector2(.18f, -.04f), new Vector2(.31f, -.78f), new Vector2(.21f, -.84f), new Vector2(.04f, -.22f),
            new Vector2(-.12f, -.84f), new Vector2(-.23f, -.8f), new Vector2(-.18f, -.04f), new Vector2(-.19f, .12f), new Vector2(-.24f, .38f),
            new Vector2(-.47f, .12f), new Vector2(-.52f, .19f), new Vector2(-.21f, .52f), new Vector2(-.07f, .58f)
        };
        private static readonly Vector2 Head = new Vector2(.015f, .71f);
        private const float HeadRadius = .125f;

        /// <summary>Draw the outline once into a texture with alpha.</summary>
        internal static Texture2D Draw()
        {
            var pixels = new Color32[Width * Height];
            float metre = Height / Metres;
            var random = new System.Random(1931);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var p = new Vector2((x + .5f - Width * .5f) / metre, (y + .5f - Height * .5f) / metre);
                    float distance = Mathf.Abs(Vector2.Distance(p, Head) - HeadRadius);
                    for (int k = 0; k + 1 < Body.Length; k++) distance = Mathf.Min(distance, Segment(p, Body[k], Body[k + 1]));
                    // Chalk wobbles and skips: the stroke width breathes along the line and the grain leaves holes.
                    float wobble = Stroke * (1 + .35f * Mathf.Sin(p.x * 41 + p.y * 29) * Mathf.Sin(p.y * 17));
                    float cover = Mathf.Clamp01((wobble - distance) / (Stroke * .45f));
                    float grain = (float)random.NextDouble();
                    float alpha = cover * Mathf.Lerp(.55f, 1, grain) * (grain < .12f ? .3f : 1);
                    pixels[y * Width + x] = new Color32(245, 245, 238, (byte)(alpha * 255));
                }
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { name = "Chalk outline", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
