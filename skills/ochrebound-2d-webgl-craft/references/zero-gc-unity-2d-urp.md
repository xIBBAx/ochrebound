# A frame with nothing to collect (Unity 2D, URP)

A garbage collection pause is a periodic hitch: it lands every few seconds whatever the scene. The cure is a frame that
allocates nothing.

## Rules for per-frame code

- No `new` of reference types, no LINQ, no string concatenation or interpolation, no lambdas that capture, no boxing (enums
  into `object`, structs into interfaces) inside `Update`, `LateUpdate` or anything they call.
- Cache `Shader.PropertyToID` results in `static readonly int` fields. Set material and renderer properties only when the
  value changed.
- Reuse arrays and lists; size them once. `FindObjectsByType` belongs at boot or on a rare event, never per frame.
- Prefer a small state machine on an `enum` and plain fields over coroutines that allocate per step.
- In a player, some engine getters allocate a managed wrapper per call (a sprite's texture, for one). Cache the result.
- Log once on an event, never per frame.

## Structure that keeps it that way

- One component per concern, created when the scene that needs it loads, checking that it belongs there (and stepping aside in
  automated runs). Each owns the textures and materials it creates and destroys them on teardown.
- Settings split into domains (display, audio, world, controls). A change raises its domain; a component listens only to the
  domains it reads, so changing the volume never rebuilds the lights.
- Everything that animates reads one scaled clock, so pausing freezes every motion where it stands.

## Measuring it honestly

- Release web players often have no "GC allocated in frame" counter. If a probe reads it and gets nothing, report "not
  measured", not zero.
- Measure allocations on a development build of the same code. Compare frame-time traces of release builds (late frames as a
  share of all frames) before and after.
- Batching: count draw calls and render-state changes per frame in a profiler capture, and watch whether a change breaks the
  SRP batcher (custom shaders need their per-material properties in one `UnityPerMaterial` buffer).

## The boot that wakes in stages

On the web, the engine can boot behind a film while parts of the scene are not yet awake. A component that finds its
partners once at its first frame will miss the late ones and work in the editor (which loads synchronously) but not on the
page. Look up again on demand, and compare the boot log lines of the web build against the editor's to find more.

## Loaders that never freeze

A loading animation run by the engine freezes while shaders compile. Run it in the page instead: CSS animations on the
compositor thread keep their pace (60 fps) while the main thread is busy, and every looping element should share one start
time so nothing drifts out of phase.
