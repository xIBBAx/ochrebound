using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>The three Pillars. Claude Code's door is warm: its lamp breathes and, when approached, the
    /// town's printed notice says the path inside is not written in this build. Codex and OpenCode stay shut:
    /// on approach their shutters tick (a small mechanical shudder) and their lamps dim. Nobody enters.</summary>
    public sealed class PillarDoor : MonoBehaviour
    {
        public string PillarId;
        public bool Open;
        public PlatformerController Body;
        public Light2D Lamp;
        public Transform Shutter;
        public TextMeshPro Notice;
        public SpriteRenderer NoticePaper;
        public float Radius = 2.2f;
        public Ochrebound.Game.Audio.SoundBank Bank;   // locked Pillars: one creak when someone comes near
        public string ShutterSound;
        float baseI, tick; Vector3 shutterRest; bool wasNear;

        void Start()
        {
            if (Lamp != null) baseI = Lamp.intensity;
            if (Shutter != null) shutterRest = Shutter.localPosition;
        }

        void Update()
        {
            if (Body == null) return;
            bool near = Vector2.Distance(Body.Position, transform.position) < Radius;
            float t = Time.time;
            if (Open)
            {
                if (Lamp != null) Lamp.intensity = baseI * (0.92f + 0.08f * Mathf.Sin(t * 1.3f));
                if (Notice != null)
                {
                    var c = Notice.color;
                    Notice.color = new Color(c.r, c.g, c.b, Mathf.MoveTowards(c.a, near ? 1f : 0f, Time.deltaTime * 2.5f));
                    if (NoticePaper != null) NoticePaper.color = new Color(1, 1, 1, Notice.color.a);
                }
            }
            else
            {
                if (near && !wasNear)
                {
                    tick = 0.45f;
                    if (Bank != null && !string.IsNullOrEmpty(ShutterSound))
                    {
                        var clip = Bank.Pick(ShutterSound, new System.Random(Mathf.RoundToInt(t * 1000f)), out var c);
                        // [AMBIENCE-FOCUS-MUTE] if (clip != null && Ochrebound.Game.Audio.AudioReady.Ready(clip)) AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : transform.position, 0.5f * c.Volume * Ochrebound.Game.Audio.AudioBus.Gain(Ochrebound.Game.Audio.Bus.World));
                    }
                }
                tick = Mathf.Max(0, tick - Time.deltaTime);
                if (Shutter != null)
                {
                    Shutter.localPosition = shutterRest + new Vector3(Mathf.Sin(tick * 90f) * 0.012f * tick, 0, 0);
                    Shutter.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(tick * 70f) * 1.6f * tick);   // a shudder, never an opening
                }
                if (Lamp != null) Lamp.intensity = Mathf.MoveTowards(Lamp.intensity, near ? baseI * 0.35f : baseI, Time.deltaTime * 0.8f);
            }
            wasNear = near;
        }
    }
}
