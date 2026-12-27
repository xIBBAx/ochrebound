using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Ochrebound.Game.World;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
using System.Collections;
using UnityEngine.Networking;
#endif

namespace Ochrebound.Game.Audio
{
    enum Cue
    {
        FootStone, FootStair, FootDirt, FootGrass, FootWood, FootMud, FootChalk, FootWater,
        Landing, Scuff, Scarf, Jacket, Effort, Collision, FlightIshia, FlightKai, Leaves,
        StitchIshia, StitchKai, StitchSettle, StitchBlocked,
        Press, Paper, PageTurn, Timber, Smith, Carpenter, Sweep, Crate, Clay, Latch, Baker,
        Crowd, Talk, TownLaugh, Coo, Bird, Wings, Owl, Fire, Well, Aqueduct, Parapet, ArchAir, HomeAir,
        ArchPulse, Tremor, Morning, Day, Dusk, Overcast, Night,
        KingBreath, KingSmirk, KingLaugh, KingMurmur, QueenBreath, QueenSmirk, QueenLaugh, QueenMurmur, Robe,
        AshkarBreath, AshkarHum, AshkarChuckle, AshkarCall, OromBreath, OromHum, OromChuckle, OromCall
    }

    enum SfxBus { Foley, Motion, Powers, Objects, Colossi, Wildlife, Ambience, Interface }

    /// <summary>Camera-relative mix coordinates for point sources and a separate virtual depth for painted actors.</summary>
    public static class SoundDistance
    {
        public readonly struct Response
        {
            public readonly float Gain, Pan, Cutoff, Wet;
            public Response(float gain, float pan, float cutoff, float wet)
            { Gain = gain; Pan = pan; Cutoff = cutoff; Wet = wet; }
        }

        public static Response At(Vector3 offset, float radius, float enclosure = 0f)
        {
            float near = radius >= 65f ? 9f : 2.3f;
            float distance = offset.magnitude;
            float at = Mathf.Max(0f, distance - near);
            float edge = Mathf.Clamp01((radius - distance) / (radius * .42f));
            float gain = near / (near + .54f * at) * edge * edge * (3f - 2f * edge);
            float air = Mathf.Clamp01((distance - 4f) / 46f);
            float cutoff = 14000f * Mathf.Pow(2100f / 14000f, air);
            float pan = .8f * offset.x / Mathf.Max(1.8f, distance);
            float wet = Mathf.Lerp(.075f, .64f, air) + enclosure * (1f - air) * .26f;
            return new Response(gain, pan, cutoff * Mathf.Lerp(1f, .72f, enclosure), wet);
        }
    }

    /// <summary>One decoded bank per street, one bounded set of mix voices. A clip arriving late never retriggers.</summary>
    sealed class SoundscapeMix : IDisposable
    {
        [Serializable] sealed class Bank { public Entry[] cues; }
        [Serializable] sealed class Entry { public string cue; public bool loop; public Take[] clips; }
        [Serializable] sealed class Take
        {
            public string file;
            public float seconds;
            [NonSerialized] public float RetryAt;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            [NonSerialized] public AudioClip Audio;
            [NonSerialized] public bool Pending;
#endif
        }
        sealed class Pool
        {
            public readonly Entry Entry;
            public readonly int[] Order;
            public int Cursor, Last = -1;
            public Pool(Entry entry)
            {
                Entry = entry; Order = new int[entry.clips.Length]; Cursor = Order.Length;
                for (int i = 0; i < Order.Length; i++) Order[i] = i;
            }
        }
        sealed class Voice
        {
            public bool Active, Loop;
            public SfxBus Bus;
            public GiantActor Origin;
            public Vector3 At;
            public float Gain, Radius, PanBias, End;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            public AudioSource Source;
            public AudioLowPassFilter Air;
            public AudioReverbFilter Room;
#endif
        }

        const int Slots = 34;
        static readonly int[] Limits = { 5, 5, 4, 5, 1, 3, 11, 2 };
        readonly Pool[] bank = new Pool[Enum.GetValues(typeof(Cue)).Length];
        readonly Voice[] voices = new Voice[Slots];
        readonly int[] occupied = new int[Limits.Length];
        readonly System.Random random = new System.Random(78101);
        readonly MonoBehaviour host;
        readonly string root;
        Vector3 ear, right = Vector3.right, forward = Vector3.forward;
        float enclosure, worldOpen, lastStep = -10f;
        Take lastFoot;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void OchreSfxInit(string root);
        [DllImport("__Internal")] static extern int OchreSfxReady(string file);
        [DllImport("__Internal")] static extern void OchreSfxWarm(string file, int urgent);
        [DllImport("__Internal")] static extern int OchreSfxPlay(int slot, string file, int bus, float rate, int loop, float volume, float pan, float hz, float wet);
        [DllImport("__Internal")] static extern void OchreSfxPlace(int slot, float volume, float pan, float hz, float wet);
        [DllImport("__Internal")] static extern void OchreSfxStop(int slot);
        [DllImport("__Internal")] static extern void OchreSfxGain(float gain, float foley, float world, float ui, float open);
        [DllImport("__Internal")] static extern void OchreSfxClose();
#else
        readonly List<Take> pending = new List<Take>(80);
        int loading;
#endif

        public SoundscapeMix(MonoBehaviour owner)
        {
            host = owner;
            root = Application.streamingAssetsPath + "/foley/";
            for (int i = 0; i < voices.Length; i++) voices[i] = new Voice();
            var json = Resources.Load<TextAsset>("Audio/WorldCues");
            if (json == null) return;
            var data = JsonUtility.FromJson<Bank>(json.text);
            Resources.UnloadAsset(json);
            foreach (var entry in data.cues)
                if (Enum.TryParse(entry.cue, out Cue cue) && entry.clips.Length > 0)
                    bank[(int)cue] = new Pool(entry);
#if UNITY_WEBGL && !UNITY_EDITOR
            OchreSfxInit(root);
#endif
        }

        public void Listen(Vector3 at, Transform camera, float inside)
        {
            ear = at;
            right = camera.right;
            forward = camera.forward;
            enclosure = inside;
        }

        public void Warm(Cue cue, bool urgent = false)
        {
            var pool = bank[(int)cue];
            if (pool == null) return;
            foreach (var take in pool.Entry.clips)
            {
                if (Time.unscaledTime < take.RetryAt) continue;
                take.RetryAt = Time.unscaledTime + 12f;
                if (Ready(take)) continue;
#if UNITY_WEBGL && !UNITY_EDITOR
                OchreSfxWarm(take.file, urgent ? 1 : 0);
#else
                if (take.Pending) continue;
                take.Pending = true;
                if (urgent) pending.Insert(0, take); else pending.Add(take);
#endif
            }
        }

        static bool Ready(Take take)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return OchreSfxReady(take.file) != 0;
#else
            return take.Audio != null;
#endif
        }

        Take Next(Cue cue)
        {
            var pool = bank[(int)cue];
            if (pool == null) return null;
            int len = pool.Order.Length;
            if (pool.Cursor == len)
            {
                for (int i = len - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (pool.Order[i], pool.Order[j]) = (pool.Order[j], pool.Order[i]);
                }
                if (len > 1 && pool.Order[0] == pool.Last)
                    (pool.Order[0], pool.Order[1]) = (pool.Order[1], pool.Order[0]);
                pool.Cursor = 0;
            }
            for (int i = pool.Cursor; i < len; i++)
            {
                int number = pool.Order[i];
                var clip = pool.Entry.clips[number];
                if (!Ready(clip) || (number == pool.Last && len > 1)) continue;
                (pool.Order[i], pool.Order[pool.Cursor]) = (pool.Order[pool.Cursor], pool.Order[i]);
                pool.Last = number; pool.Cursor++;
                return clip;
            }
            // Play a warm take when visitors reach a surface before the full pool has been decoded.
            for (int i = 0; i < len; i++)
            {
                int number = pool.Order[i];
                var clip = pool.Entry.clips[number];
                if (number != pool.Last && Ready(clip)) { pool.Last = number; return clip; }
            }
            return pool.Last >= 0 && Ready(pool.Entry.clips[pool.Last]) ? pool.Entry.clips[pool.Last] : null;
        }

        SoundDistance.Response Response(Vector3 at, float radius)
        {
            if (radius <= 0f) return new SoundDistance.Response(1f, 0f, 14000f, 0f);
            Vector3 relative = at - ear;
            float side = Vector3.Dot(relative, right);
            float depth = Vector3.Dot(relative, forward);
            float height = Mathf.Sqrt(Mathf.Max(0f, relative.sqrMagnitude - side * side - depth * depth));
            return SoundDistance.At(new Vector3(side, height, depth), radius, enclosure);
        }

        public int Play(Cue cue, SfxBus bus, Vector3 at, float strength, float radius = 0f, float pitch = 1f, float pan = 0f)
        {
            int group = (int)bus;
            int replace = -1;
            if (occupied[group] >= Limits[group])
            {
                if (bus != SfxBus.Colossi || strength < .48f) return -1;
                replace = Array.FindIndex(voices, voice => voice.Active && voice.Bus == SfxBus.Colossi && voice.Gain < .42f);
                if (replace < 0) return -1;
            }
            var response = Response(at, radius);
            if (response.Gain * strength < .0008f) return -1;
            Warm(cue, true);
            var take = Next(cue);
            if (take == null) return -1;

            if (replace >= 0) Release(replace);
            int slot = Array.FindIndex(voices, voice => !voice.Active);
            if (slot < 0) return -1;
            float now = Time.unscaledTime;
            bool loop = bank[(int)cue].Entry.loop;
            if (!loop)
            {
                float spread = bus == SfxBus.Foley ? .05f : .035f;
                pitch *= 1f + ((float)random.NextDouble() * 2f - 1f) * spread;
                strength *= Mathf.Pow(10f, ((float)random.NextDouble() * 3f - 1.5f) / 20f);
                if (bus == SfxBus.Foley)
                {
                    if (now - lastStep < .035f)
                    {
                        if (take == lastFoot) return -1;
                        strength *= .73f;
                    }
                    lastStep = now; lastFoot = take;
                }
            }

            var v = voices[slot];
            v.Origin = null; v.Bus = bus; v.At = at; v.Radius = radius; v.Gain = strength; v.PanBias = pan;
            v.Loop = loop; v.End = now + take.seconds / pitch + .065f;
            if (!Begin(slot, v, take, pitch, response)) return -1;
            v.Active = true; occupied[group]++;
            return slot;
        }

        public void Follow(int id, GiantActor origin)
        {
            if ((uint)id < (uint)voices.Length) voices[id].Origin = origin;
        }

        public bool Change(int id, Vector3 at, float strength, float radius)
        {
            if ((uint)id >= (uint)voices.Length || !voices[id].Active || !voices[id].Loop) return false;
            var voice = voices[id]; voice.At = at; voice.Gain = strength; voice.Radius = radius;
            return true;
        }

        public void Release(int id)
        {
            if ((uint)id >= (uint)voices.Length || !voices[id].Active) return;
            var v = voices[id];
            v.Active = false;
            occupied[(int)v.Bus]--;
#if UNITY_WEBGL && !UNITY_EDITOR
            OchreSfxStop(id);
#else
            if (v.Source != null) v.Source.Stop();
#endif
        }

        public void DropOneShots()
        {
            for (int i = 0; i < voices.Length; i++)
                if (voices[i].Active && !voices[i].Loop && voices[i].Bus != SfxBus.Interface) Release(i);
        }

        public void Tick(float open)
        {
            worldOpen = open;
#if UNITY_WEBGL && !UNITY_EDITOR
            OchreSfxGain(SettingsService.Current.Master * AudioBus.Effects, FoleyGain, WorldGain,
                InterfaceGain, worldOpen);
#else
            while (loading < 2 && pending.Count > 0)
            {
                Take file = pending[0]; pending.RemoveAt(0);
                loading++;
                host.StartCoroutine(Read(file));
            }
#endif
            float now = Time.unscaledTime;
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                if (!v.Active) continue;
                if (!v.Loop && now >= v.End) { Release(i); continue; }
                if (v.Origin != null)
                {
                    var anchor = v.Origin.NeckWorld();
                    anchor.z = v.At.z;
                    v.At = anchor;
                }
                var p = Response(v.At, v.Radius);
#if UNITY_WEBGL && !UNITY_EDITOR
                OchreSfxPlace(i, p.Gain * v.Gain, Mathf.Clamp(p.Pan + v.PanBias, -.95f, .95f), p.Cutoff, p.Wet);
#else
                Apply(v, p);
#endif
            }
        }

        static float FoleyGain => AudioBus.Volume(Bus.World) * AudioBus.CinematicFade;
        static float WorldGain => AudioBus.Volume(Bus.Ambience) * AudioBus.Bloom * AudioBus.CinematicFade;
        static float InterfaceGain => AudioBus.Volume(Bus.Interface);

        bool Begin(int id, Voice v, Take take, float pitch, SoundDistance.Response p)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return OchreSfxPlay(id, take.file, (int)v.Bus, pitch, v.Loop ? 1 : 0, p.Gain * v.Gain,
                Mathf.Clamp(p.Pan + v.PanBias, -.95f, .95f), p.Cutoff, p.Wet) != 0;
#else
            if (v.Source == null)
            {
                // Filters are per source, so every pool slot gets its own object.
                var go = new GameObject("World audio voice");
                go.transform.SetParent(host.transform, false);
                v.Source = go.AddComponent<AudioSource>();
                v.Source.playOnAwake = false; v.Source.spatialBlend = 0f;
                v.Air = go.AddComponent<AudioLowPassFilter>();
                v.Room = go.AddComponent<AudioReverbFilter>();
                v.Room.reverbPreset = AudioReverbPreset.User;
                v.Room.room = -1300; v.Room.roomHF = -2600; v.Room.decayTime = 1.75f;
                v.Room.reflectionsDelay = .027f; v.Room.reverbDelay = .038f;
            }
            v.Source.clip = take.Audio; v.Source.loop = v.Loop; v.Source.pitch = pitch;
            Apply(v, p);
            v.Source.Play();
            return true;
#endif
        }

#if !(UNITY_WEBGL && !UNITY_EDITOR)
        void Apply(Voice v, SoundDistance.Response p)
        {
            float bus = v.Bus == SfxBus.Interface ? InterfaceGain : (int)v.Bus < (int)SfxBus.Objects ? FoleyGain : WorldGain;
            float open = v.Bus == SfxBus.Interface ? 1f : worldOpen;
            v.Source.volume = Mathf.Clamp01(v.Gain * p.Gain * bus * open * AudioBus.Effects);
            v.Source.panStereo = Mathf.Clamp(p.Pan + v.PanBias, -.95f, .95f);
            v.Air.cutoffFrequency = p.Cutoff;
            v.Room.reverbLevel = (int)(2000f * Mathf.Log10(Mathf.Max(.00001f, p.Wet * .42f)));
        }

        IEnumerator Read(Take take)
        {
            using var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(root, take.file)).AbsoluteUri, AudioType.OGGVORBIS);
            req.timeout = 12;
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                take.Audio = DownloadHandlerAudioClip.GetContent(req);
                if (take.Audio != null) take.Audio.name = take.file;
            }
            loading--;
            take.Pending = false;
        }
#endif

        public void Dispose()
        {
            for (int i = 0; i < voices.Length; i++) Release(i);
#if UNITY_WEBGL && !UNITY_EDITOR
            OchreSfxClose();
#else
            foreach (var pool in bank)
                if (pool != null) foreach (var take in pool.Entry.clips)
                    if (take.Audio != null) UnityEngine.Object.Destroy(take.Audio);
#endif
        }
    }
}
