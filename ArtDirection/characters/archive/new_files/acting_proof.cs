// Play mode (26 Nov 2026, the children's acting overhaul): one scripted run, non-blocking (onBeforeRender), every rendered
// frame logged to D/acting.csv, stills to D/*.png. Phases:
//  A  stroll right ~5 s (stills every 3rd frame through one stride: walk_*.png), let go (stop + settle stills: stop_*.png)
//  B  stand ~50 s: the SiblingDirector's beats (a still 1.1 s into each, and 2.0 s for paired beats: beat_*.png);
//     at the 3rd beat, the stick for 0.25 s mid-beat (interrupt: unwind, then the first step)
//  C  the giants laugh every few seconds (GiantDirector set to the QA cadence): standing reactions (react_*.png), then a
//     stroll right/left while they laugh (gaze banks: gaze_*.png)
//  D  stroll over the stair, the Door's grass and the road (motes by kind; a still just after each surface's first burst)
// Read D/acting.csv afterwards (tools/qa/acting_report.py).
using System.Collections.Generic;
using System.Linq;
using Ochrebound.Game;
using Ochrebound.Game.World;
using Ochrebound.Core.Movement;
if (!EditorApplication.isPlaying) return "not playing";
var old = System.AppDomain.CurrentDomain.GetData("ochre_act_stop") as System.Action; old?.Invoke();
string D = System.IO.File.ReadAllText("D:/ochrebound-tools/um/live/acting_args.txt").Trim();
System.IO.Directory.CreateDirectory(D);
PlatformerController ishia = null, kai = null;
foreach (var pc in Object.FindObjectsByType<PlatformerController>(FindObjectsSortMode.None)) if (pc.GetComponent<Companion>() == null) ishia = pc; else kai = pc;
var di = ishia.GetComponent<CharacterAnimationDriver>(); var dk = kai.GetComponent<CharacterAnimationDriver>();
var sib = Object.FindFirstObjectByType<SiblingDirector>();
var gd = Object.FindFirstObjectByType<GiantDirector>();
var fx = Object.FindFirstObjectByType<GroundFX>();
if (sib == null || fx == null) return $"scene not rebuilt (sibling director {sib != null}, ground fx {fx != null})";
var motes = fx.GetComponentsInChildren<SpriteRenderer>(true);
string laughNow = ""; float laughAt = -1f;
System.Action<GiantActor, Transform> onLaugh = (g, t) => { laughNow = g.DisplayName + (g.Titan ? "(T)" : ""); laughAt = Time.time; };
System.Action<GiantActor> onEnd = g => { laughNow = ""; };
GiantDirector.LaughBegan += onLaugh; GiantDirector.LaughEnded += onEnd;
var csv = new System.Text.StringBuilder();
csv.Append("t,phase,ix,ivx,imode,isprite,iplant,ilx,irx,igaze,kx,kvx,kmode,ksprite,kplant,klx,krx,kgaze,beat,laugh,dust,fleck,blade,hold\n");
var walker = new Stick();
float y0 = ishia.Position.y;
ishia.Input.Script = walker;
float t0 = Time.time; int frame = 0; string phase = "A"; float phaseAt = 0f;
int shots = 0; string lastBeat = null; float beatSeen = -1f; int beatN = 0; bool interrupted = false; float interruptAt = -1f;
var shotAt = new List<(float at, string name)>();
string lastLaugh = ""; int reactN = 0; int gazeShots = 0;
var seenKinds = new HashSet<string>(); var prevCounts = new int[3];
void Shot(string name) { ScreenCapture.CaptureScreenshot($"{D}/{name}.png"); shots++; }
int[] Count() { var c = new int[3]; foreach (var r in motes) { if (!r.enabled || r.sprite == null) continue; string n = r.sprite.name; if (n.Contains("blade")) c[2]++; else if (n.Contains("fleck")) c[1]++; else c[0]++; } return c; }
UnityEngine.Events.UnityAction probe = null;
System.Action stop = () => { Application.onBeforeRender -= probe; if (ishia != null) ishia.Input.Script = null; GiantDirector.LaughBegan -= onLaugh; GiantDirector.LaughEnded -= onEnd; System.IO.File.WriteAllText($"{D}/acting.csv", csv.ToString()); };
probe = () =>
{
    if (!EditorApplication.isPlaying) { stop(); return; }
    float t = Time.time - t0, pt = t - phaseAt; frame++;
    var c = Count();
    csv.Append(string.Format(System.Globalization.CultureInfo.InvariantCulture,
        "{0:0.0000},{1},{2:0.0000},{3:0.000},{4},{5},{6},{7:0.0000},{8:0.0000},{9},{10:0.0000},{11:0.000},{12},{13},{14},{15:0.0000},{16:0.0000},{17},{18},{19},{20},{21},{22},{23}\n",
        t, phase, ishia.Position.x, ishia.Model.Velocity.X, di.Mode, di.Anim.CurrentDrawing != null && di.Anim.CurrentDrawing.Sprite != null ? di.Anim.CurrentDrawing.Sprite.name : "-",
        Planted(di), FootX(di, 0), FootX(di, 1), di.GazeShown, kai.Position.x, kai.Model.Velocity.X, dk.Mode,
        dk.Anim.CurrentDrawing != null && dk.Anim.CurrentDrawing.Sprite != null ? dk.Anim.CurrentDrawing.Sprite.name : "-", Planted(dk), FootX(dk, 0), FootX(dk, 1), dk.GazeShown,
        sib.CurrentBeat ?? "", laughNow, c[0], c[1], c[2], ishia.HoldMove ? 1 : 0));
    for (int i = shotAt.Count - 1; i >= 0; i--) if (t >= shotAt[i].at) { Shot(shotAt[i].name); shotAt.RemoveAt(i); }
    switch (phase)
    {
        case "A":
            walker.X = pt < 5.0f ? 1f : 0f;
            if (pt > 2.2f && pt < 3.6f && frame % 3 == 0) Shot($"walk_{frame:00000}");
            if (pt > 5.0f && pt < 6.4f && frame % 3 == 0) Shot($"stop_{frame:00000}");
            if (pt > 7.0f) { phase = "B"; phaseAt = t; ishia.Teleport(new Vector2(8.6f, y0)); kai.Teleport(new Vector2(7.45f, y0)); }
            break;
        case "B":
            walker.X = 0f;
            {
                string b = sib.CurrentBeat;
                if (b != null && b != lastBeat)
                {
                    beatN++; beatSeen = t;
                    bool pair = b.Length < 2 || b[1] != '_';
                    shotAt.Add((t + 1.1f, $"beat_{beatN:00}_{b}_a")); if (pair) shotAt.Add((t + 2.0f, $"beat_{beatN:00}_{b}_b"));
                    if (beatN == 3 && !interrupted) { interrupted = true; interruptAt = t + 0.8f; }
                }
                lastBeat = b;
                if (interrupted && interruptAt > 0f && t >= interruptAt && t < interruptAt + 0.25f) walker.X = 1f;
                if (interrupted && interruptAt > 0f && t >= interruptAt + 0.25f && t < interruptAt + 1.2f) { walker.X = 0f; if (t < interruptAt + 0.3f) Shot($"interrupt_{frame:00000}"); }
            }
            if (pt > 52f)
            {
                phase = "C"; phaseAt = t;
                if (gd != null) { gd.FirstGap = 1.5f; gd.Gap = new Vector2(3f, 5f); gd.WorkerChance = 0f; gd.TitanWeight = 1f; gd.LiveReset(); }
            }
            break;
        case "C":
            walker.X = pt < 26f ? 0f : (pt < 32f ? 1f : (pt < 38f ? -1f : 0f));
            if (laughNow != "" && laughNow != lastLaugh && pt < 26f) { reactN++; shotAt.Add((t + 1.0f, $"react_{reactN:00}_{laughNow.Replace(' ', '_')}_a")); shotAt.Add((t + 2.2f, $"react_{reactN:00}_{laughNow.Replace(' ', '_')}_b")); }
            lastLaugh = laughNow;
            if (pt >= 26f && (di.GazeShown != "walk" || dk.GazeShown != "walk") && gazeShots < 8 && frame % 6 == 0) { gazeShots++; Shot($"gaze_{gazeShots:00}_{di.GazeShown}_{dk.GazeShown}"); }
            if (pt > 40f) { phase = "D"; phaseAt = t; ishia.Teleport(new Vector2(8.2f, y0)); kai.Teleport(new Vector2(7.05f, y0)); }
            break;
        case "D":
            walker.X = pt < 16f ? 1f : 0f;
            {
                for (int k = 0; k < 3; k++)
                {
                    string kind = k == 0 ? "dust" : k == 1 ? "fleck" : "blade";
                    if (c[k] > prevCounts[k] && !seenKinds.Contains(kind) && (k != 0 || c[1] == 0 && c[2] == 0))
                    { seenKinds.Add(kind); shotAt.Add((t + 0.06f, $"fx_{kind}_a")); shotAt.Add((t + 0.2f, $"fx_{kind}_b")); }
                }
                for (int k = 0; k < 3; k++) prevCounts[k] = c[k];
            }
            if (pt > 18f) { stop(); System.IO.File.AppendAllText($"{D}/done.txt", $"done {shots} stills\n"); }
            break;
    }
};
Application.onBeforeRender += probe;
System.AppDomain.CurrentDomain.SetData("ochre_act_stop", stop);
$"acting proof running (non-blocking, ~2.5 min): {D}";

static int Planted(CharacterAnimationDriver d) { d.FeetWorld(out _, out _, out int p); return p; }
static float FootX(CharacterAnimationDriver d, int k) { d.FeetWorld(out float l, out float r, out _); return k == 0 ? l : r; }
class Stick : PlayerInput2D.IScript
{
    public float X;
    public MoveInput Sample(int step) => new MoveInput { X = X };
}
