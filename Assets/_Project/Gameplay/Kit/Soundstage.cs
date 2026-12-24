using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Workshop;

namespace Breakwater
{
    /// <summary>
    /// Every sound of the district, made in code when the city opens: the street bed, rain, the brass score,
    /// pooled one-shot voices for shots, punches and blasts, and a looping siren on the patrol car and on the ambulance.
    /// </summary>
    internal sealed class Soundstage
    {
        /// <summary>The sounds. Clip names equal these names.</summary>
        public enum Cue { Fire, Explosion, Rain, Step, Engine, Brass, Reload, Deal, Thunder, Skid, Punch, City, Siren, Wail, Bell }

        /// <summary>Music level and effects level, 0 to 1.</summary>
        public float Music = .58f, Volume = .8f;

        private const int Rate = 32000;
        private const float Tau = 2 * PI;
        private const int Voices = 10;              // one-shots at the same time; a quiet one gives way to a loud one
        private const float Seam = .25f;            // seconds of crossfade that join the end of a loop to its start
        private const float Silent = .004f;         // a loop below this level stops playing

        // Seconds per clip, in the order of Cue. Sirens and bells hold whole cycles, so their loops do not click.
        private static readonly float[] Lengths = { 1.31f, 3.8f, 6, .26f, 2, 16, .72f, .88f, 5, 2, .42f, 8, 2.4f, 4, 1.6f };
        // Which one-shot may take the voice of another: a punch never silences a blast.
        private static readonly int[] Priority = { 2, 4, 0, 0, 0, 0, 1, 3, 3, 0, 1, 0, 0, 0, 2 };

        private readonly AudioClip[] clips = new AudioClip[Lengths.Length];
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly float[] voiceEnds = new float[Voices];
        private readonly AudioSource city, rain, score, patrolSiren, ambulanceSiren;
        private readonly Transform root;
        private readonly System.Random random = new System.Random(313);
        private int cursor;

        /// <summary>Make every clip and hang the sources under a child "District audio" of the city.</summary>
        public Soundstage(Workshop art, Transform parent)
        {
            for (int i = 0; i < clips.Length; i++) clips[i] = art.Keep(Make((Cue)i));
            root = Node("District audio", parent, default);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source("Voice " + i, Cue.Fire, false, 1);
            city = Source("City", Cue.City, true, 0);
            rain = Source("Rain", Cue.Rain, true, 0);
            score = Source("Brass", Cue.Brass, true, 0);
            patrolSiren = Source("PatrolSiren", Cue.Siren, true, 1);
            ambulanceSiren = Source("AmbulanceSiren", Cue.Wail, true, 1);
            // A siren must be heard from a block away and fade over the whole district.
            foreach (var siren in new[] { patrolSiren, ambulanceSiren })
            {
                siren.minDistance = 9;
                siren.maxDistance = 260;
                siren.dopplerLevel = .35f;
            }
        }

        private AudioSource Source(string name, Cue cue, bool loop, float spatial)
        {
            var source = Node(name, root, default).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0;
            source.minDistance = 5;
            source.maxDistance = 80;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.dopplerLevel = .17f;
            source.spatialBlend = spatial;
            source.clip = clips[(int)cue];
            return source;
        }

        // ---------------------------------------------------------------- mixing
        /// <summary>Start the street bed and the score when the district opens, and silence everything when it closes.</summary>
        public void SetDistrictActive(bool on)
        {
            root.gameObject.SetActive(on);
            if (!on) return;
            if (!city.isPlaying) city.Play();
            if (!score.isPlaying) score.Play();
        }

        /// <summary>
        /// Balance the beds every frame. The ledger and menus raise the music and duck the street, a conversation ducks both,
        /// rain (0 to 1) brings up the downpour, and a far camera thins out the street.
        /// </summary>
        public void DistrictMix(bool ledger, bool talking, float rainfall, float cameraDistance, float dt)
        {
            float fade = 1 - Exp(-dt * 5);
            float wet = Clamp01(rainfall), far = Clamp01((cameraDistance - 40) / 110);
            float duck = (ledger ? .25f : 1) * (talking ? .55f : 1);
            float street = .34f * (1 - .75f * wet) * (1 - .55f * far) * duck;
            float storm = wet > .02f ? (.24f + .5f * wet) * (1 - .3f * far) * duck : 0;
            float music = (ledger ? .43f : .21f) * (talking ? .6f : 1);
            Blend(city, street * Volume, fade);
            Blend(rain, storm * Volume, fade);
            Blend(score, music * Music, fade);
        }

        /// <summary>
        /// A looping siren rides on each car while it answers a call, fades in and out, and stops when the car parks
        /// or the game is paused. One source per car, so sirens never stack, whatever the game speed.
        /// </summary>
        public void DistrictSirens(Transform patrolCar, bool patrolResponding, Transform ambulance, bool ambulanceResponding, float dt)
        {
            Siren(patrolSiren, patrolCar, 1.7f, patrolResponding, dt);
            Siren(ambulanceSiren, ambulance, 1.9f, ambulanceResponding, dt);
        }

        private void Siren(AudioSource siren, Transform car, float roof, bool on, float dt)
        {
            if (car) siren.transform.position = car.position + Vector3.up * roof;
            float target = on && car ? .9f * Volume : 0;
            // Quick to start so the first wail is heard, quick to die so a pause is silent at once.
            float rate = on ? 6 : 9;
            siren.volume = MoveTowards(Lerp(siren.volume, target, 1 - Exp(-dt * rate)), target, dt * .25f);
            if (target > 0 && !siren.isPlaying) siren.Play();
            else if (target == 0 && siren.isPlaying && siren.volume < Silent) siren.Stop();
        }

        /// <summary>A silent loop for an engine or for tyres. Steer it every frame with <see cref="Drone"/>.</summary>
        internal AudioSource Motor(string name, Cue cue) => Source(name, cue, true, 1);

        /// <summary>Move a loop with its car and glide to a new loudness and pitch. At zero it stops.</summary>
        internal void Drone(AudioSource source, Vector3 at, float volume, float pitch, float dt)
        {
            source.transform.position = at;
            source.pitch = Lerp(source.pitch, pitch, 1 - Exp(-dt * 6));
            Blend(source, volume * Volume, 1 - Exp(-dt * (volume > 0 ? 8 : 14)));
        }

        // A loop plays only while it can be heard.
        private static void Blend(AudioSource source, float target, float fade)
        {
            source.volume = Lerp(source.volume, target, fade);
            if (target > Silent && !source.isPlaying) source.Play();
            else if (target <= Silent && source.isPlaying && source.volume < Silent) source.Stop();
        }

        /// <summary>Play a one-shot at a place. Only the order confirmation is heard flat, everything else comes from where it happens.</summary>
        public void Play(Cue cue, Vector3 position, float volume = 1)
        {
            int voice = Voice(cue);
            if (voice < 0) return;                  // everything playing matters more
            var source = voices[voice];
            source.transform.position = position;
            source.spatialBlend = cue == Cue.Deal ? 0 : 1;
            source.volume = volume * Volume;
            source.pitch = Random.Range(.94f, 1.07f);
            source.clip = clips[(int)cue];
            source.Play();
            voiceEnds[voice] = Time.unscaledTime + source.clip.length / source.pitch;
        }

        // A free voice, else the oldest voice of no higher rank. Ranks keep punches from cutting off a blast.
        private int Voice(Cue cue)
        {
            float now = Time.unscaledTime;
            for (int k = 0; k < voices.Length; k++)
            {
                int i = (cursor + k) % voices.Length;
                if (!voices[i].isPlaying || now >= voiceEnds[i]) { cursor = i + 1; return i; }
            }
            int pick = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                int rank = Priority[(int)Cue.Fire];
                for (int c = 0; c < clips.Length; c++) if (voices[i].clip == clips[c]) rank = Priority[c];
                if (rank > Priority[(int)cue]) continue;
                if (pick < 0 || voiceEnds[i] < voiceEnds[pick]) pick = i;
            }
            return pick;
        }

        // ---------------------------------------------------------------- synthesis
        private AudioClip Make(Cue cue)
        {
            bool loop = cue is Cue.Rain or Cue.Engine or Cue.Brass or Cue.Skid or Cue.City or Cue.Siren or Cue.Wail;
            int length = (int)(Rate * Lengths[(int)cue]), join = loop ? (int)(Rate * Seam) : 0;
            var wave = new float[length + join];
            Synthesize(cue, wave);
            var samples = new float[length];
            float peak = 0;
            for (int i = 0; i < length; i++)
            {
                float v = wave[i];
                // The end of a loop runs on into its start: blend the extra tail over the first samples.
                if (i < join) v = Lerp(wave[length + i], v, i / (float)join);
                else if (!loop) v *= Min(1, (length - i) * .005f);
                samples[i] = v;
                peak = Max(peak, Abs(v));
            }
            float gain = peak > .92f ? .92f / peak : 1;
            for (int i = 0; i < length; i++) samples[i] *= gain;
            var clip = AudioClip.Create(cue.ToString(), length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void Synthesize(Cue cue, float[] wave)
        {
            float low = 0, mid = 0;
            int[] bass = { 38, 45, 41, 36, 34, 41, 37, 33, 31, 38, 34, 35, 33, 40, 43, 37 };
            int[] lead = { 65, 69, 72, 76, 69, 67, 65, 64, 62, 65, 69, 72, 67, 65, 64, 60, 58, 62, 65, 69, 62, 60, 58, 57, 61, 64, 67, 70, 69, 67, 64, 61 };
            float Hz(int note) => 440 * Pow(2, (note - 69) / 12f);
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)random.NextDouble() * 2 - 1;
                low += (n - low) * .024f;
                mid += (n - mid) * .23f;
                float v = 0;
                switch (cue)
                {
                    case Cue.Rain:
                        v = low * .62f + mid * .17f + n * .029f + Sin(Tau * 49 * t) * .009f;
                        break;
                    case Cue.City:
                        v = CityBed(t, low, mid);
                        break;
                    case Cue.Engine:
                        float p = Tau * 37 * t;
                        v = (Sin(p) + Sin(p * 2) * .69f + Sin(p * 4 + .4f * Sin(p)) * .34f + Sin(p * 7) * .18f) * .16f + low * .53f;
                        break;
                    case Cue.Brass:
                        float beat = t % 1, off = t % .5f;
                        float hz = Hz(lead[(int)(t * 2) % 32]);
                        float q = Tau * hz * off + Sin(Tau * 4 * off) * .11f;
                        float leadVoice = Sin(q + .29f * Sin(q)) + .18f * Sin(2 * q);
                        v = Sin(Tau * Hz(bass[(int)t % 16]) * beat) * Exp(-beat * 4) * .43f;
                        v += leadVoice * Exp(-off * 6) * Min(1, off * 57) * .138f;
                        v += Sin(Tau * hz * .5f * off) * Exp(-off * 7) * .09f;
                        v += n * Exp(-off * 37) * .048f;
                        break;
                    case Cue.Fire:
                        v = n * Exp(-t * 82) + mid * Exp(-t * 15) * 1.76f + Sin(Tau * (134 - 295 * t) * t) * Exp(-t * 25);
                        v += low * (.67f + .48f * Sin(t * 82)) * Exp(-t * 3);
                        break;
                    case Cue.Explosion:
                    case Cue.Thunder:
                        v = (low * 3.4f + mid * .59f + Sin(Tau * (52 - 4 * t) * t) * .24f) * Exp(-t * 1.39f)
                            + (cue == Cue.Explosion ? n * Exp(-t * 12) : low * Sin(13 * t) * Exp(-.64f * t));
                        break;
                    case Cue.Step:
                        v = (mid + Sin(Tau * 89 * t) * .68f) * Exp(-t * 31) + n * .18f * Exp(-t * 9);
                        break;
                    case Cue.Reload:
                        v = (n * .73f + .26f * Sin(Tau * 1630 * t)) * Exp(-Abs(t - .14f) * 98)
                            + (mid * 1.34f + Sin(Tau * 431 * t) * .6f) * Exp(-Abs(t - .53f) * 57);
                        break;
                    case Cue.Skid:
                        v = n * .17f + mid * .36f + .13f * Sin(Tau * 739 * t + Sin(22 * t) * 6);
                        break;
                    case Cue.Punch:
                        // A dull body blow: a falling low thump under a short slap of cloth and skin.
                        v = Sin(Tau * (95 - 70 * t) * t) * Exp(-t * 16) * .9f + mid * Exp(-t * 60) * 1.3f + n * Exp(-t * 140) * .35f;
                        break;
                    case Cue.Siren:
                        v = Siren(t, 700, 240, 2.4f, n) * .5f;
                        break;
                    case Cue.Wail:
                        // Hand-cranked ambulance siren with the bell rung twice a second over it.
                        v = Siren(t, 600, 260, 4, n) * .4f + Bell(t % .5f) * .45f;
                        break;
                    case Cue.Bell:
                        v = Bell(t) + Bell(Max(0, t - .32f)) * (t > .32f ? 1 : 0);
                        break;
                    default:
                        v = (Sin(Tau * 587 * t) + .64f * Sin(Tau * 880 * t)) * .31f * Exp(-t * 5);
                        break;
                }
                wave[i] = Clamp(v, -1, 1);
            }
        }

        // A mechanical siren: the rotor spins up and down once per cycle. The pitch is f(t) = middle - swing * cos(2 pi t / cycle),
        // and its phase is the exact integral of that, so middle * cycle whole turns make the clip loop without a click.
        private static float Siren(float t, float middle, float swing, float cycle, float noise)
        {
            float phase = Tau * (middle * t - swing * cycle / Tau * Sin(Tau * t / cycle));
            float spin = .5f - .5f * Cos(Tau * t / cycle);
            float body = Sin(phase) + .38f * Sin(2 * phase) + .17f * Sin(3 * phase) + .07f * Sin(5 * phase);
            return body * (.65f + .35f * spin) + noise * .05f * spin;
        }

        // One stroke of a brass hand bell: inharmonic partials that ring out.
        private static float Bell(float t)
        {
            float ring = Sin(Tau * 1180 * t) + .6f * Sin(Tau * 2760 * t) * Exp(-t * 3) + .35f * Sin(Tau * 3940 * t) * Exp(-t * 5);
            return ring * Exp(-t * 6) * Min(1, t * 400) * .5f;
        }

        // Distant traffic, voices and footsteps in a long murmur, with a horn now and then.
        private static float CityBed(float t, float low, float mid)
        {
            float rumble = low * .9f + Sin(Tau * 31 * t) * .02f;
            float murmur = mid * .12f * (.6f + .4f * Sin(Tau * .37f * t) * Sin(Tau * .11f * t));
            float horn = t % 8 > 5.1f && t % 8 < 5.45f ? (Sin(Tau * 330 * t) + .5f * Sin(Tau * 415 * t)) * .05f : 0;
            return rumble + murmur + horn;
        }
    }
}
