using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static M;

[StructLayout(LayoutKind.Sequential)]
struct Prim             // one rounded bone, already projected to the screen
{
    public V4 a, b;     // x, y, depth, radius
    public V4 sh;       // shadow end points on the ground
    public V4 up;       // "back of the cat" direction in view space, w = blend softness
    public V4 info, bb;     // part, t0, t1, which ear (1 or -1)
}
[StructLayout(LayoutKind.Sequential)]
struct Uniforms
{
    public V4 view, headC, headF, headL, headU, fur, fur2, eye, pupil, outline, line, inner, acc;
    public V4 p1;       // pattern, outline width, eye mode, eye open
    public V4 p2;       // mouth, spinner (-1 = none), nose, eye size
    public V4 p3, p4, bbox, viewport;       // shadow alpha, pupil size, animal, unused
}
enum Part { body = 0, neck, head, foreleg, forelow, hindleg, hindlow, paw, ear, tail, acc, white, muzzle, spike, plate, frill, horn, fin, comb, beak, wattle, plume, shell, leaf, claw, snout, hoof }

sealed class RigFrame
{
    public List<Prim> prims = new List<Prim>(80);
    public Uniforms u;
    public V2 head, earTop, paw;
    public List<V2[]> bones = new List<V2[]>();
}

/// Canvas: 240 x 220 units, ground point of the cat at (120, 58), y up.
sealed partial class Rig
{
    public const float CanvasW = 240, CanvasH = 220, OriginX = 120, OriginY = 58;
    const float camS = 0.42f, camC = 0.9075f;       // camera looks down about 25 degrees
    public static V2 ProjectGround(float x, float y) => new V2(x, y * camS);

    static readonly float[] Sides = { 1, -1 };
    static V3 Unit(V3 v) => v.Unit;
    readonly RigFrame frame = new RigFrame();
    readonly Pose pose; readonly float ch, sh, cx, sx, cy, sy; readonly bool rolling;
    V3 F, L, U, axis, dorsal, neckEnd;
    float hs, hr, cr, stride, phase;
    readonly List<(V3 p, float r, float t)> tailPts = new List<(V3 p, float r, float t)>();
    List<V2> tailBones;

    // Legs built directly from the torso counter its travel while planted.
    float StepBack(float offset) => stride * frac(phase + offset);

    Rig(Pose p, float heading)
    {
        pose = p; ch = cos(heading); sh = sin(heading); cx = cos(p.rollX); sx = sin(p.rollX); cy = cos(p.rollY); sy = sin(p.rollY);
        rolling = abs(p.rollX) > 0.01f || abs(p.rollY) > 0.01f;
    }
    V3 Rot(V3 v) { if (!rolling) return v; var a = new V3(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy); return new V3(a.x, a.y * cx - a.z * sx, a.y * sx + a.z * cx); }
    V3 World(V3 q)
    {
        const float pivot = 23;
        q.z -= pivot; q = Rot(q); q.z += pivot;
        q.x *= 1 - pose.squash * 0.5f; q.y *= 1 - pose.squash * 0.5f; q.z = q.z * (1 + pose.squash) + pose.lift;
        return new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z);
    }
    V3 ViewDir(V3 d) { var q = Rot(d); var w = new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z); return new V3(w.x, w.y * camS + w.z * camC, -w.y * camC + w.z * camS); }
    static V3 Proj(V3 w) => new V3(w.x + OriginX, w.y * camS + w.z * camC + OriginY, -w.y * camC + w.z * camS);
    static V2 Ground(V3 w) => new V2(w.x + w.z * 0.24f + OriginX, (w.y - w.z * 0.02f) * camS + OriginY - 1);
    V2 Flat(V3 p) { var q = Proj(World(p)); return new V2(q.x, q.y); }
    V3 H(float f, float l, float u) => pose.head + (F * f + L * l + U * u) * hs;

    void Add(V3 a, float ra, V3 b, float rb, Part part, float k, V3? up = null, float t0 = 0, float t1 = 1, float side = 0)
    {
        V3 wa = World(a), wb = World(b); V2 ga = Ground(wa), gb = Ground(wb);
        var pa = Proj(wa); var pb = Proj(wb);
        float margin = max(ra, rb) + k + 2.5f;
        frame.prims.Add(new Prim {
            a = new V4(pa, ra), b = new V4(pb, rb), sh = new V4(ga.x, ga.y, gb.x, gb.y),
            up = new V4(ViewDir(up ?? new V3(0, 0, 1)), k), info = new V4((float)part, t0, t1, side),
            bb = new V4(min(pa.x, pb.x) - margin, min(pa.y, pb.y) - margin,
                        max(pa.x, pb.x) + margin, max(pa.y, pb.y) + margin)
        });
    }

    public static RigFrame Build(Pose pose, Style s, float heading, EyeMode eyes, float spinner,
        float time, float shadow = 1, bool bones = false, float wind = 0, bool portrait = false,
        float speed = 0, float gait = 1.3f, float phase = 0)
    {
        if (s.animal == Animal.corgi) {
            pose.hip.z = max(14, pose.hip.z - 8.5f);
            pose.chest.z = max(15, pose.chest.z - 8);
            pose.head.z = max(24, pose.head.z - 7.5f);
            pose.hip.x -= 3.5f; pose.chest.x += 2.5f; pose.head.x += 2;
        }
        return new Rig(pose, heading).Run(s, eyes, spinner, time, shadow, bones, wind, portrait, speed, gait, phase);
    }

    RigFrame Run(Style s, EyeMode eyes, float spinner, float time, float shadow, bool bones, float wind, bool portrait,
        float speed, float gait, float phase)
    {
        // Torso
        axis = Unit(pose.chest - pose.hip);
        dorsal = Unit(new V3(-axis.z, 0, axis.x) + new V3(0, 0, 0.001f));
        hr = pose.hipR * s.chub; cr = pose.chestR * s.chub;
        stride = speed > 0 ? speed / max(0.2f, gait) : 0;
        this.phase = phase;

        // Head frame
        var cyaw = cos(pose.headYaw); var syaw = sin(pose.headYaw); var cp = cos(pose.headPitch); var sp = sin(pose.headPitch); var cr2 = cos(pose.headRoll); var sr = sin(pose.headRoll);
        F = new V3(cyaw * cp, syaw * cp, sp); var L0 = new V3(-syaw, cyaw, 0); var U0 = V3.Cross(F, L0);
        L = L0 * cr2 + U0 * sr; U = U0 * cr2 - L0 * sr;
        var profile = s.animal.Profile();
        hs = s.head * (profile?.headSize ?? 1) * 1.1f;
        neckEnd = V3.Mix(pose.chest, pose.head, 0.6f);
        if (bones) tailBones = new List<V2>();
        float radius = profile == null
            ? BespokeBody(s, portrait, bones, time)
            : ProfileBody(s, profile, portrait, bones);
        return Finish(s, eyes, spinner, time, shadow, bones, wind, portrait, radius);
    }

    float BespokeBody(Style s, bool portrait, bool bones, float time)
    {
        Add(pose.hip, hr, pose.chest, cr, Part.body, k: 0, up: dorsal);
        if (s.animal.isBird()) {
            // Birds: a rooster has a shortTail, feathered neck; a goose has a long, slim S-curved neck
            // that rises from the chest, bows back, then curves forward into the small head.
            if (s.animal == Animal.goose) {
                var c = pose.chest; var h = pose.head;
                var pts = new (V3, float)[] { (c + new V3(1, 0, 2), 8.2f * hs), (V3.Mix(c, h, 0.30f) + new V3(-5.5f, 0, 0), 6.2f * hs), (V3.Mix(c, h, 0.58f) + new V3(-4.5f, 0, 0), 5.3f * hs), (V3.Mix(c, h, 0.82f) + new V3(0.5f, 0, 0), 4.9f * hs), (h + new V3(-1, 0, -6) * hs, 5.2f * hs), };
                for (int i = 1; i < pts.Length; i++) {
                    Add(pts[i - 1].Item1, pts[i - 1].Item2, pts[i].Item1, pts[i].Item2, Part.neck, k: 4, up: dorsal, t0: (float)(i - 1) / 4, t1: (float)(i) / 4);
                }
            } else {
                var c = pose.chest;
                Add(c + new V3(0, 0, 2), cr * 0.78f, V3.Mix(c, pose.head, 0.6f) + new V3(1, 0, 0), 10.5f * hs, Part.neck, k: 7, up: dorsal, t0: 0, t1: 0.6f);
                Add(V3.Mix(c, pose.head, 0.6f) + new V3(1, 0, 0), 10.5f * hs, pose.head + new V3(-1, 0, -7) * hs, 8.5f * hs, Part.neck, k: 6, up: dorsal, t0: 0.6f, t1: 1);
            }
        } else if (s.animal.isGiraffe()) {
            // A giraffe's neck is a long, slightly S-curved chain of four tapering links.
            var c = pose.chest; var h = pose.head;
            var pts = new (V3, float)[] { (c + new V3(2, 0, 3), 8.0f * hs), (V3.Mix(c, h, 0.30f) + new V3(-3.0f, 0, 0), 6.6f * hs), (V3.Mix(c, h, 0.60f) + new V3(-2.5f, 0, 0), 5.6f * hs), (V3.Mix(c, h, 0.86f) + new V3(1.0f, 0, 0), 5.0f * hs), (h + new V3(-1, 0, -4) * hs, 4.6f * hs), };
            for (int i = 1; i < pts.Length; i++) {
                Add(pts[i - 1].Item1, pts[i - 1].Item2, pts[i].Item1, pts[i].Item2, Part.neck, k: 5, up: dorsal, t0: (float)(i - 1) / 4, t1: (float)(i) / 4);
            }
        } else {
            Add(pose.chest, cr * 0.92f, neckEnd, 13 * hs, Part.neck, k: 9, up: dorsal);
        }
        int headStart = frame.prims.Count;
        var R = 19 * hs;
        if (s.animal.isBird()) {
            // Birds have proportionally smaller, rounder heads than mammals.
            if (s.animal == Animal.goose) { Add(H(-2, 0, 1), 10.2f * hs, H(3, 0, -1.5f), 9.2f * hs, Part.head, k: 5, up: U); }
            else if (s.animal == Animal.penguin) { Add(H(-1.5f, 0, 2), 14.5f * hs, H(2.5f, 0, -2), 13.8f * hs, Part.head, k: 6, up: U); }
            else if (s.animal == Animal.owl) { Add(H(-1, 0, 2), 16.5f * hs, H(2.5f, 0, -2), 15.8f * hs, Part.head, k: 7, up: U); }
            else { Add(H(-1.5f, 0, 1.5f), 12.5f * hs, H(3, 0, -2.5f), 11 * hs, Part.head, k: 6, up: U); }
        } else if (s.animal == Animal.dolphin) {
            // Rounded dolphin melon forehead
            Add(H(-2, 0, 2.5f), 16.2f * hs, H(5.5f, 0, 0.5f), 13.0f * hs, Part.head, k: 7, up: U);
        } else if (s.animal == Animal.turtle) {
            Add(H(-1, 0, 1.5f), 12.8f * hs, H(3, 0, -1.5f), 11.4f * hs, Part.head, k: 6, up: U);
        } else if (s.animal == Animal.giraffe) {
            // A giraffe's head is small and narrow, carried at the top of a very long neck.
            Add(H(-1.5f, 0, 1), 12.5f * hs, H(3, 0, -2), 11 * hs, Part.head, k: 5, up: U);
        } else if (s.animal == Animal.crab) {
            // A crab's carapace is a broad, flat shield; the head merges into it.
            Add(H(-3, 0, 1), 12.5f * hs, H(2, 0, -1), 11.5f * hs, Part.head, k: 5, up: U);
        } else if (s.animal == Animal.frog) {
            // A frog has a wide, flat, wedge-shaped head with bulging eyes on top.
            Add(H(-3, 0, 0.5f), 14 * hs, H(4, 0, -2.5f), 11.5f * hs, Part.head, k: 6, up: U);
        } else if (s.animal == Animal.squirrel) {
            Add(H(-1.5f, 0, 1.5f), 13.5f * hs, H(3, 0, -2), 12.2f * hs, Part.head, k: 6, up: U);
        } else if (s.animal == Animal.pig) {
            // A pig's head is a rounded wedge with a big flat snout disc at the front.
            Add(H(-1.5f, 0, 1.5f), 14.5f * hs, H(3.5f, 0, -2.5f), 12.5f * hs, Part.head, k: 6, up: U);
        } else if (s.animal == Animal.hedgehog) {
            // A hedgehog's face tapers to a fine pointy snframe.
            Add(H(-1.5f, 0, 1.5f), 13 * hs, H(3, 0, -2.5f), 11.5f * hs, Part.head, k: 6, up: U);
        } else if (s.animal == Animal.shark) {
            Add(H(-2, 0, 1.5f), 16.5f * hs, H(4, 0, -2.5f), 13.5f * hs, Part.head, k: 7, up: U);
        } else if (s.animal == Animal.seal) {
            Add(H(-1.5f, 0, 1.5f), 16.8f * hs, H(2.5f, 0, -2.5f), 15.2f * hs, Part.head, k: 7, up: U);
        } else {
            Add(H(-1.5f, 0, 2), 18 * hs, H(3, 0, -3), 16 * hs, Part.head, k: 8, up: U);
        }
        if (s.animal == Animal.fox || s.animal == Animal.dog) { Add(H(8, 0, -6), 10 * hs, H(s.animal == Animal.fox ? 23 : 19, 0, -7), (s.animal == Animal.fox ? 3.2f : 7) * hs, Part.muzzle, k: 5, up: U); }
        if (s.animal == Animal.bear) { Add(H(8, 0, -6), 9 * hs, H(15, 0, -6), 7 * hs, Part.muzzle, k: 3, up: U); }
        if (s.animal == Animal.panda) { Add(H(8, 0, -6), 8.5f * hs, H(14, 0, -6.5f), 6.5f * hs, Part.muzzle, k: 3, up: U); }
        if (s.animal == Animal.redpanda) { Add(H(8, 0, -6), 8 * hs, H(16, 0, -7), 4.6f * hs, Part.muzzle, k: 4, up: U); }
        if (s.animal.isDino()) {
            // Long reptile snout; the T-Rex has the heaviest one, the pink dino a shortTail cute one.
            float len = s.animal == Animal.trex ? 25 : (s.animal == Animal.pinkdino ? 18 : 21);
            float tip = s.animal == Animal.trex ? 7.2f : (s.animal == Animal.triceratops ? 5.2f : 6);
            Add(H(7, 0, -5), 11 * hs, H(len, 0, -7.5f), tip * hs, Part.muzzle, k: 4.5f, up: U);
        }
        if (s.animal.isFish()) {
            // A fish has a blunt snout instead of a furry muzzle, and gill slits behind it.
            Add(H(6, 0, -4), 11 * hs, H(15, 0, -6), 7 * hs, Part.muzzle, k: 3.5f, up: U);
        }
        if (s.animal == Animal.giraffe) {
            // A long, tapering muzzle with a dark nose bridge.
            Add(H(7, 0, -3.5f), 8.5f * hs, H(20, 0, -5.5f), 5.0f * hs, Part.muzzle, k: 3.5f, up: U);
        }
        if (s.animal == Animal.pig) {
            // The famous flat pink snout disc: a wide, shortTail cylinder with two nostrils.
            Add(H(10, 0, -4.5f), 9.5f * hs, H(18, 0, -5.5f), 8.2f * hs, Part.snout, k: 2.5f, up: U);
            foreach (var side in Sides) {
                Add(H(15.5f, side * 2.4f, -5.2f), 1.5f * hs, H(15.5f, side * 2.4f, -5.2f), 1.5f * hs, Part.snout, k: 1.0f, up: U);
            }
        }
        if (s.animal == Animal.crab) {
            // Two big pincers held in front of the face, each a two-segment claw.
            foreach (var side in Sides) {
                var rootPoint = H(6, side * 8, -6);
                var knuckle = rootPoint + new V3(4, side * 3, 3);
                Add(rootPoint, 5.0f * hs, knuckle, 4.2f * hs, Part.claw, k: 2.5f, up: U);
                Add(knuckle, 4.2f * hs, knuckle + new V3(7, side * 2.5f, 3.5f), 2.4f * hs, Part.claw, k: 2.0f, up: U);
                Add(knuckle + new V3(7, side * 2.5f, 3.5f), 2.4f * hs, knuckle + new V3(11, side * 2.0f, 7.0f), 0.9f * hs, Part.claw, k: 1.5f, up: U);
            }
        }
        if (s.animal == Animal.frog) {
            // A wide mouth line and two bulging eye bumps on top of the head.
            Add(H(9, 0, -3.0f), 6.0f * hs, H(17, 0, -4.5f), 4.6f * hs, Part.muzzle, k: 2.5f, up: U);
            foreach (var side in Sides) {
                Add(H(-1, side * 8.5f, 8.5f), 5.4f * hs, H(-1, side * 9.5f, 9.0f), 5.2f * hs, Part.acc, k: 1.5f, up: U);
            }
        }
        if (s.animal == Animal.squirrel) {
            // A shortTail, blunt muzzle.
            Add(H(7.5f, 0, -4.5f), 7.0f * hs, H(14.5f, 0, -5.5f), 5.0f * hs, Part.muzzle, k: 3.0f, up: U);
        }
        if (s.animal == Animal.hedgehog) {
            // A fine pointed snframe.
            Add(H(8, 0, -4.0f), 5.2f * hs, H(18, 0, -5.0f), 1.6f * hs, Part.muzzle, k: 2.0f, up: U);
        }
        if (s.animal == Animal.shark) {
            // Sleek pointed shark snout extending forward from the head.
            Add(H(6, 0, -2.0f), 11.2f * hs, H(23.5f, 0, -4.8f), 3.4f * hs, Part.muzzle, k: 3.5f, up: U);
        }
        if (s.animal == Animal.seal) {
            // Plump, rounded white seal muzzle with soft whisker-pad cheeks.
            Add(H(7.5f, 0, -5.5f), 8.0f * hs, H(14.5f, 0, -6.5f), 6.0f * hs, Part.muzzle, k: 3.0f, up: U);
            foreach (var side in Sides) {
                Add(H(8.5f, side * 3.8f, -6.5f), 5.2f * hs, H(12.5f, side * 4.5f, -7.2f), 4.6f * hs, Part.muzzle, k: 2.5f, up: U);
            }
        }
        if (s.animal == Animal.capybara) {
            // Iconic boxy/long chill capybara snout + a tangerine with a tiny green leaf on its head!
            Add(H(6.5f, 0, -2.5f), 12.2f * hs, H(20.0f, 0, -4.5f), 9.4f * hs, Part.muzzle, k: 4.5f, up: U);
            var orange = H(-1.0f, 0, 19.2f);
            Add(orange, 6.2f * hs, orange + U * 0.9f * hs, 6.0f * hs, Part.acc, k: 0.8f, up: U);
            Add(orange + U * 5.8f * hs, 1.4f * hs, orange + U * 8.4f * hs + L * 4.4f * hs, 1.8f * hs, Part.leaf, k: 0.6f, up: U);
        }
        if (s.animal == Animal.corgi) {
            Add(H(7.5f, 0, -5.5f), 9.5f * hs, H(19.0f, 0, -6.8f), 5.2f * hs, Part.muzzle, k: 4.0f, up: U);
        }
        if (s.animal == Animal.dolphin) {
            // Slender smiling bottlenose dolphin rostrum jutting cleanly below the melon forehead.
            Add(H(9.5f, 0, -4.8f), 5.5f * hs, H(29.0f, 0, -6.2f), 2.3f * hs, Part.muzzle, k: 2.2f, up: U);
        }
        if (s.animal == Animal.giraffe) {
            // Two ossicones: the little knobbed horns on top of a giraffe's skull.
            foreach (var side in Sides) {
                Add(H(-1, side * 4.5f, 12), 2.6f * hs, H(-2, side * 5.5f, 21), 1.6f * hs, Part.horn, k: 1.0f, up: F);
                Add(H(-2, side * 5.5f, 21), 2.4f * hs, H(-2.5f, side * 5.5f, 23.5f), 2.2f * hs, Part.horn, k: 1.2f, up: F);
            }
        }
        if (s.animal == Animal.penguin) {
            // Neat pointed orange penguin beak.
            Add(H(9.5f, 0, -2.2f), 4.6f * hs, H(22.0f, 0, -5.5f), 0.9f * hs, Part.beak, k: 1.2f, up: U);
        }
        if (s.animal == Animal.owl) {
            // Small sharp yellow owl beak tucked neatly between the big golden eyes.
            Add(H(11.0f, 0, -2.5f), 3.4f * hs, H(17.5f, 0, -6.8f), 0.7f * hs, Part.beak, k: 1.0f, up: U);
            // Two perky owl ear tufts (plumicorns)
            foreach (var side in Sides) {
                Add(H(-1, side * 11.5f, 11.5f), 4.2f * hs, H(-3, side * 15.5f, 20.5f * s.ears), 1.4f * hs, Part.plume, k: 1.8f, up: F);
            }
        }
        if (s.animal == Animal.rooster) {
            // Short, pointed yellow beak: a cone from the face to a sharp tip.
            Add(H(7.5f, 0, -2.2f), 4.2f * hs, H(20.5f, 0, -6.2f), 0.55f * hs, Part.beak, k: 1.2f, up: U);
            // Comb: four serrated lobes whose roots sit inside the crown and whose tips rise well above it.
            var lobes = new (float, float, float)[] { (-8.0f, 9.0f, 3.2f), (-2.8f, 13.0f, 3.8f), (2.6f, 12.2f, 3.7f), (7.4f, 8.6f, 3.1f) };
            foreach (var (fx, hgt, rad) in lobes) {
                var rootPoint = H(fx, 0, 7.2f);
                Add(rootPoint, rad * hs, rootPoint + U * hgt * hs - F * 0.8f * hs, rad * 0.38f * hs, Part.comb, k: 1.1f, up: L);
            }
            // Wattles: two red lobes hanging symmetrically under the beak.
            foreach (var side in Sides) {
                Add(H(10.2f, side * 1.6f, -7.2f), 2.8f * hs, H(9.4f, side * 2.0f, -15.5f), 2.3f * hs, Part.wattle, k: 1.0f, up: U);
            }
        } else if (s.animal == Animal.goose) {
            // Broad, flat orange goose bill, slightly wider toward the tip, plus a small basal knob.
            Add(H(6.0f, 0, -3.6f), 3.0f * hs, H(21.5f, 0, -4.8f), 2.4f * hs, Part.beak, k: 1.2f, up: U);
            Add(H(6.5f, 3.6f * hs, -3.6f), 2.2f * hs, H(21.0f, 4.4f * hs, -4.8f), 1.8f * hs, Part.beak, k: 1.6f, up: U);
            Add(H(6.5f, -3.6f * hs, -3.6f), 2.2f * hs, H(21.0f, -4.4f * hs, -4.8f), 1.8f * hs, Part.beak, k: 1.6f, up: U);
            Add(H(5.2f, 0, 0.6f), 3.2f * hs, H(8.0f, 0, 3.4f), 2.6f * hs, Part.beak, k: 1.6f, up: U);
        }

        // Ears
        var e = s.ears; var earTilt = pose.earBack;
        foreach (var side in Sides) {
            switch (s.animal) {
            case Animal.trex: case Animal.triceratops: case Animal.stegosaurus: case Animal.pinkdino: {
                break;  // dinosaurs have no ears; crests and horns replace them
            }
            case Animal.panda: {
                Add(H(-2, side * 13, 12), 7.6f * e, H(-3 - 4 * earTilt, side * 15.5f, 18), 7.6f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.bunny: {
                var flop = 0.12f + earTilt * 0.7f;
                var mid = H(-3 - 18 * flop, side * 9, 12 + 22 * e); var tip = H(-4 - 46 * flop, side * (11 + 6 * flop), 10 + 46 * e * (1 - flop * 0.5f));
                Add(H(-1, side * 7, 11), 6, mid, 7.2f, Part.ear, k: 5, up: F, t0: 0, t1: 0.5f, side: side);
                Add(mid, 7.2f, tip, 3.6f, Part.ear, k: 3, up: F, t0: 0.5f, t1: 1, side: side);
                break;
            }
            case Animal.bear: {
                Add(H(-2, side * 12, 12), 7 * e, H(-3 - 4 * earTilt, side * 14, 17), 7 * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.dog: {
                Add(H(-2, side * 13, 12), 6, H(-3 - 6 * earTilt, side * 20, 6), 7.5f * e, Part.ear, k: 3, up: F, t1: 0.5f, side: side);
                Add(H(-3 - 6 * earTilt, side * 20, 6), 7.5f * e, H(-2 - 12 * earTilt, side * 21, 6 - 15 * e), 6 * e, Part.ear, k: 2, up: F, t0: 0.5f, side: side);
                break;
            }
            case Animal.fish: {
                // Pectoral fins sit where ears would be: a broad rootPoint at the gills that
                // tapers to a soft trailing tip that swishes with the swimming motion.
                var swing = sin(time * 3.2f + side * 1.7f) * 2.2f;
                Add(H(-2, side * 11, -4), 9.5f * e, H(-13 - 6 * earTilt, side * (23 + swing), -10 - 5 * e), 3.4f * e, Part.fin, k: 4, up: F);
                break;
            }
            case Animal.capybara: {
                // Small rounded ears set back high on the chill capybara head
                Add(H(-4.5f, side * 11.5f, 11.5f), 5.0f * e, H(-6.5f - 3 * earTilt, side * 13.5f, 14.8f), 4.4f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.corgi: {
                // Iconic huge upright triangular corgi ears!
                var tall = (29 - 6 * earTilt) * e * (1 - pose.tuck * 0.45f);
                var mid = H(-2.5f - 4 * earTilt, side * (12.5f + 2 * earTilt), 9 + tall * 0.52f);
                var tip = H(-4.5f - 10 * earTilt, side * (16.5f + 5 * earTilt), 9 + tall);
                Add(H(-2, side * 9.5f, 7), 11.5f, mid, 7.6f, Part.ear, k: 5, up: F, t0: 0, t1: 0.5f, side: side);
                Add(mid, 7.6f, tip, 1.8f + pose.tuck * 2.5f, Part.ear, k: 4, up: F, t0: 0.5f, t1: 1, side: side);
                break;
            }
            case Animal.crab: {
                // A crab has stalked eyes instead of ears; the eye stalks are drawn as thin legs.
                break;
            }
            case Animal.frog: {
                // Frogs have no ears at all: their tympanum sits flush on the head.
                break;
            }
            case Animal.squirrel: {
                // Tall, rounded squirrel ears with a slight tuft.
                Add(H(-2, side * 9.5f, 10), 6.5f * e, H(-3 - 3 * earTilt, side * 11.5f, 19), 5.4f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.pig: {
                // Floppy triangular pig ears.
                Add(H(-2, side * 11, 10), 6.2f * e, H(-4 - 5 * earTilt, side * 15.5f, 12.5f), 4.0f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.hedgehog: {
                // Tiny round hedgehog ears, mostly hidden by the spines.
                Add(H(-2, side * 10, 9), 4.0f * e, H(-3 - 2 * earTilt, side * 11.5f, 12), 3.4f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.giraffe: {
                // Small, leaf-shaped giraffe ears set high on the skull.
                Add(H(-3, side * 8.5f, 9), 4.6f * e, H(-5 - 3 * earTilt, side * 10.5f, 14), 3.6f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case Animal.shark: case Animal.seal: case Animal.dolphin: case Animal.turtle: case Animal.rooster: case Animal.goose: case Animal.penguin: case Animal.owl: {
                break;  // marine animals and birds have no external ears
            }
            default: {
                // Two bones, wide in the middle, for a leaf shape instead of a spike.
                var tall = (24 - 6 * earTilt) * e * (1 - pose.tuck * 0.55f);
                var mid = H(-2.5f - 4 * earTilt, side * (11 + 2 * earTilt), 9 + tall * 0.5f); var tip = H(-4 - 11 * earTilt, side * (13 + 6 * earTilt), 9 + tall);
                Add(H(-2, side * 9, 7), 10.5f, mid, 6.9f, Part.ear, k: 6, up: F, t0: 0, t1: 0.5f, side: side);
                Add(mid, 6.9f, tip, 1.5f + pose.tuck * 3, Part.ear, k: 5, up: F, t0: 0.5f, t1: 1, side: side);
                break;
            }
            }
        }

        int headEnd = frame.prims.Count;

        // Legs: shoulder -> knee -> paw
        void leg(V3 root, V3 paw, bool front) {
            float bend = front ? -2 : 4;
            var knee = V3.Mix(root, paw, 0.52f) + new V3(bend, 0, 0);
            var foot = paw + new V3(3.2f, 0, 0);
            Add(root, front ? 8 : 9.4f, knee, 6.7f, front ? Part.foreleg : Part.hindleg, k: 6, t1: 0.5f);
            Add(knee, 6.7f, paw, 6, front ? Part.forelow : Part.hindlow, k: 4, t0: 0.5f);
            Add(paw, 6.2f, foot, 6, Part.paw, k: 2);
            if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(knee), Flat(paw), Flat(foot) }); }
        }
        if (s.animal.isCrab()) {
            // Eight jointed legs fan out sideways from the carapace, plus two eyestalks.
            for (int i = 0; i < 4; i++) {
                float side = i < 2 ? 1 : -1;
                var k = (float)(i % 2);
                var root = pose.hip + new V3(4 - k * 5, side * (hr * 0.62f), 0 + k * 3);
                var knee = root + new V3(-4 - k * 3, side * (11 + k * 4), -3);
                var back = StepBack(k * 0.5f + (side > 0 ? 0 : 0.25f));
                var foot = root + new V3(-9 - k * 4, side * (22 + k * 6) - back, 1);
                Add(root, 3.6f, knee, 2.4f, Part.foreleg, k: 2, t1: 0.5f);
                Add(knee, 2.4f, foot, 1.3f, Part.forelow, k: 1.5f, t0: 0.5f);
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(knee), Flat(foot) }); }
            }
            // Two long eyestalks rising from the front of the carapace.
            foreach (var side in Sides) {
                var rootPoint = pose.chest + new V3(8, side * 4.5f, 3);
                Add(rootPoint, 1.8f, rootPoint + new V3(3, side * 2.0f, 8), 2.4f, Part.claw, k: 1.5f, up: U);
            }
        } else if (s.animal.isFrog()) {
            // A frog's hind legs are enormous folded haunches; the front pair is small.
            foreach (var (side, paw) in new[] { ((float)(1), pose.fl), ((float)(-1), pose.fr) }) {
                var root = pose.chest + new V3(2, side * 5, -4);
                var knee = new V3(root.x - 6, root.y + side * 5, 6);
                Add(root, 4.4f, knee, 3.4f, Part.foreleg, k: 3, t1: 0.5f);
                Add(knee, 3.4f, paw, 2.8f, Part.forelow, k: 2, t0: 0.5f);
                Add(paw, 3.4f, paw + new V3(5, 0, -1), 3.0f, Part.paw, k: 1.5f);
            }
            foreach (var (side, paw) in new[] { ((float)(1), pose.hl), ((float)(-1), pose.hr) }) {
                // A frog's thigh bulges far out sideways, which is its most recognisable shape.
                var root = pose.hip + new V3(3, side * 6, -2);
                var thigh = new V3(root.x - 1, root.y + side * 15, 15);
                var knee = new V3(root.x - 7, root.y + side * 13, 8);
                var shin = new V3(paw.x - 3, paw.y + side * 3, 5);
                Add(root, 9.5f, thigh, 8.0f, Part.hindleg, k: 4, t1: 0.4f);
                Add(thigh, 8.0f, knee, 5.4f, Part.hindleg, k: 3, t0: 0.4f, t1: 0.75f);
                Add(knee, 5.4f, shin, 3.6f, Part.hindlow, k: 2.5f, t0: 0.75f);
                Add(shin, 4.0f, paw + new V3(8, 0, -1), 3.0f, Part.paw, k: 1.5f);
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(thigh), Flat(knee), Flat(shin), Flat(paw) }); }
            }
        } else if (s.animal.isSquirrel()) {
            // A squirrel sits up on its haunches; the front paws are held close to the chest.
            foreach (var (side, paw) in new[] { ((float)(1), pose.fl), ((float)(-1), pose.fr) }) {
                var root = pose.chest + new V3(1, side * 5.5f, -3);
                var elbow = new V3(root.x + 4, root.y + side * 3.5f, -8);
                Add(root, 3.6f, elbow, 3.0f, Part.foreleg, k: 2.5f, t1: 0.5f);
                Add(elbow, 3.0f, paw, 2.6f, Part.forelow, k: 2, t0: 0.5f);
                Add(paw, 3.0f, paw + new V3(4, 0, -1), 2.6f, Part.paw, k: 1.5f);
            }
            foreach (var (side, paw) in new[] { ((float)(1), pose.hl), ((float)(-1), pose.hr) }) {
                var root = pose.hip + new V3(0, side * 6, -3);
                var knee = new V3(root.x - 4, root.y + side * 4.5f, 9);
                Add(root, 7.2f, knee, 5.4f, Part.hindleg, k: 3.5f, t1: 0.5f);
                Add(knee, 5.4f, paw, 3.6f, Part.hindlow, k: 2.5f, t0: 0.5f);
                Add(paw, 4.4f, paw + new V3(6, 0, -1), 3.4f, Part.paw, k: 1.5f);
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(knee), Flat(paw) }); }
            }
        } else if (s.animal.isGiraffe()) {
            // A giraffe has four very long, very thin legs ending in small hooves.
            foreach (var (side, paw) in new[] { ((float)(1), pose.fl), ((float)(-1), pose.fr) }) {
                var root = pose.chest + new V3(0, side * 6, -3);
                var knee = new V3(root.x + 2, root.y + side * 2, -2);
                Add(root, 3.4f, knee, 2.4f, Part.foreleg, k: 2, t1: 0.5f);
                Add(knee, 2.4f, paw, 1.8f, Part.forelow, k: 1.5f, t0: 0.5f);
                Add(paw, 2.4f, paw + new V3(3, 0, 0), 2.2f, Part.hoof, k: 1.2f);
            }
            foreach (var (side, paw) in new[] { ((float)(1), pose.hl), ((float)(-1), pose.hr) }) {
                var root = pose.hip + new V3(-1, side * 6, -3);
                var knee = new V3(root.x - 2, root.y + side * 2, -2);
                Add(root, 3.6f, knee, 2.6f, Part.hindleg, k: 2, t1: 0.5f);
                Add(knee, 2.6f, paw, 2.0f, Part.hindlow, k: 1.5f, t0: 0.5f);
                Add(paw, 2.6f, paw + new V3(-3, 0, 0), 2.4f, Part.hoof, k: 1.2f);
            }
        } else if (s.animal.isBird()) {
            // Two slender bird legs only, coloured like the beak (orange / yellow), with toes or a webbed foot.
            foreach (var (side, paw) in new[] { ((float)(1), pose.hl), ((float)(-1), pose.hr) }) {
                var root = pose.hip + new V3(2, side * 5.5f, -6);
                var ankle = new V3(paw.x - 1, paw.y, paw.z + 3.5f);
                Add(root, 3.6f, ankle, 2.3f, Part.beak, k: 2);
                Add(ankle, 2.3f, new V3(paw.x, paw.y, max(paw.z, 1.6f)), 2.0f, Part.beak, k: 1.5f);
                var fx = paw.x; var fy = paw.y; float fz = 1.4f;
                if (s.animal == Animal.goose || s.animal == Animal.penguin) {
                    // Webbed foot: three toes joined by a flat web.
                    Add(new V3(fx - 1, fy, fz), 3.2f, new V3(fx + 9, fy, fz - 0.4f), 4.6f, Part.beak, k: 2);
                    foreach (var t in new float[] { (float)(-1), 0, 1 }) { Add(new V3(fx + 1, fy, fz), 1.3f, new V3(fx + 10, fy + t * 4.2f, fz - 0.5f), 0.9f, Part.beak, k: 1); }
                } else {
                    foreach (var t in new float[] { (float)(-1), 0, 1 }) { Add(new V3(fx, fy, fz), 1.5f, new V3(fx + 8.5f, fy + t * 3.6f, fz - 0.4f), 0.8f, Part.beak, k: 1); }
                    Add(new V3(fx, fy, fz), 1.3f, new V3(fx - 4.5f, fy, fz - 0.2f), 0.7f, Part.beak, k: 1);  // back toe
                }
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(ankle), Flat(paw) }); }
            }
        } else if (!s.animal.isOcean()) {
            leg(pose.chest + new V3(0, 6, -3), pose.fl, front: true); leg(pose.chest + new V3(0, -6, -3), pose.fr, front: true);
            leg(pose.hip + new V3(-1, 7, -3), pose.hl, front: false); leg(pose.hip + new V3(-1, -7, -3), pose.hr, front: false);
        }

        if (s.animal.isFish()) {
            // A fish has no legs. The front pair becomes pectoral fins (see above) and the
            // lower body carries a pair of small pelvic fins plus a single anal fin.
            foreach (var side in Sides) {
                var p = pose.hip + new V3(-1, side * 7, -3);
                Add(p, 5.5f, p + new V3(-6, side * 5, -7), 2.2f, Part.fin, k: 3, up: new V3(0, 0, 1));
            }
            var a = pose.hip + new V3(-1, 0, -3) - new V3(0, 0, 4);
            Add(a, 6.5f, a + new V3(-9, 0, -13), 2.0f, Part.fin, k: 3, up: new V3(0, 1, 0));
        }

        if (s.animal == Animal.giraffe) {
            // A long, tapering muzzle with a dark nose bridge.
            Add(H(7, 0, -3.5f), 8.5f * hs, H(20, 0, -5.5f), 5.0f * hs, Part.muzzle, k: 3.5f, up: U);
        }
        if (s.animal == Animal.pig) {
            // The famous flat pink snout disc: a wide, shortTail cylinder with two nostrils.
            Add(H(10, 0, -4.5f), 9.5f * hs, H(18, 0, -5.5f), 8.2f * hs, Part.snout, k: 2.5f, up: U);
            foreach (var side in Sides) {
                Add(H(15.5f, side * 2.4f, -5.2f), 1.5f * hs, H(15.5f, side * 2.4f, -5.2f), 1.5f * hs, Part.snout, k: 1.0f, up: U);
            }
        }
        if (s.animal == Animal.crab) {
            // Two big pincers held in front of the face, each a two-segment claw.
            foreach (var side in Sides) {
                var rootPoint = H(6, side * 8, -6);
                var knuckle = rootPoint + new V3(4, side * 3, 3);
                Add(rootPoint, 5.0f * hs, knuckle, 4.2f * hs, Part.claw, k: 2.5f, up: U);
                Add(knuckle, 4.2f * hs, knuckle + new V3(7, side * 2.5f, 3.5f), 2.4f * hs, Part.claw, k: 2.0f, up: U);
                Add(knuckle + new V3(7, side * 2.5f, 3.5f), 2.4f * hs, knuckle + new V3(11, side * 2.0f, 7.0f), 0.9f * hs, Part.claw, k: 1.5f, up: U);
            }
        }
        if (s.animal == Animal.frog) {
            // A wide mouth line and two bulging eye bumps on top of the head.
            Add(H(9, 0, -3.0f), 6.0f * hs, H(17, 0, -4.5f), 4.6f * hs, Part.muzzle, k: 2.5f, up: U);
            foreach (var side in Sides) {
                Add(H(-1, side * 8.5f, 8.5f), 5.4f * hs, H(-1, side * 9.5f, 9.0f), 5.2f * hs, Part.acc, k: 1.5f, up: U);
            }
        }
        if (s.animal == Animal.squirrel) {
            // A shortTail, blunt muzzle.
            Add(H(7.5f, 0, -4.5f), 7.0f * hs, H(14.5f, 0, -5.5f), 5.0f * hs, Part.muzzle, k: 3.0f, up: U);
        }
        if (s.animal == Animal.hedgehog) {
            // A fine pointed snframe.
            Add(H(8, 0, -4.0f), 5.2f * hs, H(18, 0, -5.0f), 1.6f * hs, Part.muzzle, k: 2.0f, up: U);
        }
        if (s.animal == Animal.shark) {
            // Wide swept-back triangular pectoral fins + small lower pelvic fins.
            var swing = sin(time * 3.8f) * 2.4f;
            foreach (var side in Sides) {
                var flap = side > 0 ? pose.fl.z : pose.fr.z;
                var root = pose.chest + new V3(3, side * (cr * 0.68f), -6);
                var mid = pose.chest + new V3(-5, side * (cr * 0.95f + 11 * e), -11 + flap * 0.5f);
                var tip = pose.chest + new V3(-16, side * (cr * 0.95f + 20 * e + swing * side), -13 + flap * 0.9f);
                Add(root, 6.8f * e, mid, 4.6f * e, Part.fin, k: 3.0f, up: new V3(0, 0, 1));
                Add(mid, 4.6f * e, tip, 1.5f * e, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
                Add(root + new V3(-7, 0, -1), 4.5f * e, mid, 3.6f * e, Part.fin, k: 2.5f, up: new V3(0, 0, 1));
                var pv = pose.hip + new V3(2, side * (hr * 0.55f), -7);
                Add(pv, 4.2f, pv + new V3(-9, side * 7, -5), 1.4f, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
            }
        }

        if (s.animal == Animal.dolphin) {
            // Curved sleek dolphin pectoral flippers
            var swing = sin(time * 3.8f) * 2.2f;
            foreach (var side in Sides) {
                var root = pose.chest + new V3(3, side * (cr * 0.68f), -6);
                var mid = pose.chest + new V3(-4, side * (cr * 0.90f + 10 * e), -11);
                var tip = pose.chest + new V3(-14, side * (cr * 0.90f + 17 * e + swing * side), -13);
                Add(root, 5.8f * e, mid, 4.0f * e, Part.fin, k: 2.8f, up: new V3(0, 0, 1));
                Add(mid, 4.0f * e, tip, 1.4f * e, Part.fin, k: 1.8f, up: new V3(0, 0, 1));
            }
        }

        if (s.animal == Animal.turtle) {
            // Large domed emerald-green carapace shell riding over the torso
            var shBack = pose.hip + new V3(-4.5f, 0, 5.0f);
            var shFront = pose.chest + new V3(-3.5f, 0, 5.5f);
            Add(shBack, 19.0f * s.chub, shFront, 19.5f * s.chub, Part.shell, k: 4.5f, up: dorsal);
            foreach (var side in Sides) {
                Add(shBack + new V3(2, side * 9.0f * s.chub, -3.5f), 11.0f * s.chub, shFront + new V3(-1, side * 9.0f * s.chub, -3.5f), 11.0f * s.chub, Part.shell, k: 4.0f, up: dorsal);
            }
            // Wide flat paddle-shaped front flippers that row while moving
            foreach (var (side, paw) in new[] { ((float)(1), pose.fl), ((float)(-1), pose.fr) }) {
                var root = pose.chest + new V3(5, side * (cr * 0.72f), -4);
                var fwd = (paw.x - 12) * 0.85f;
                var lift = max(0, paw.z - 4) * 0.7f;
                var mid = pose.chest + new V3(2 + fwd, side * (cr * 0.95f + 13 * e), -7 + lift * 0.6f);
                var tip = pose.chest + new V3(-8 + fwd * 1.1f, side * (cr * 0.95f + 23 * e), -9 + lift);
                Add(root, 6.2f * e, mid, 5.4f * e, Part.fin, k: 3.0f, up: new V3(0, 0, 1));
                Add(mid, 5.4f * e, tip, 2.4f * e, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(mid), Flat(tip) }); }
            }
            // Small trailing hind flippers
            foreach (var (side, paw) in new[] { ((float)(1), pose.hl), ((float)(-1), pose.hr) }) {
                var root = pose.hip + new V3(-3, side * (hr * 0.68f), -5);
                var fwd = (paw.x + 14) * 0.5f;
                var tip = pose.hip + new V3(-14 + fwd, side * (hr * 0.85f + 9), -7);
                Add(root, 4.8f, tip, 2.6f, Part.fin, k: 2.5f, up: new V3(0, 0, 1));
            }
        }

        if (s.animal == Animal.seal) {
            // Pair of flat, paddle-like front flippers that row while walking and wave on paw clicks.
            foreach (var (side, paw) in new[] { ((float)(1), pose.fl), ((float)(-1), pose.fr) }) {
                var root = pose.chest + new V3(2, side * (cr * 0.72f), -6);
                var lift = max(0, paw.z - 4) * 0.9f;
                var fwd = (paw.x - 10) * 0.7f;
                var mid = pose.chest + new V3(-2 + fwd, side * (cr * 0.85f + 9 * e), -10 + lift * 0.7f);
                var tip = pose.chest + new V3(-9 + fwd * 1.1f, side * (cr * 0.85f + 16 * e), -12 + lift * 1.1f);
                Add(root, 6.2f * e, mid, 5.2f * e, Part.fin, k: 3.5f, up: new V3(0, 0, 1));
                Add(mid, 5.2f * e, tip, 3.0f * e, Part.fin, k: 2.5f, up: new V3(0, 0, 1));
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(mid), Flat(tip) }); }
            }
        }

        if (s.animal.isBird()) {
            var flap = (pose.fl.z + pose.fr.z) * 0.45f;
            foreach (var side in Sides) {
        if (s.animal == Animal.penguin) {
                    // Sleek black penguin flipper-wings hanging neatly at the sides
                    var shoulder = pose.chest + new V3(0, side * (cr * 0.78f), 2);
                    var mid = V3.Mix(pose.chest, pose.hip, 0.55f) + new V3(1, side * (hr * 0.96f + flap * 0.7f), 0 + flap);
                    var tip = pose.hip + new V3(-1, side * (hr * 0.85f + flap * 1.2f), -7 + flap * 1.5f);
                    Add(shoulder, 5.8f, mid, 4.6f, Part.fin, k: 2.5f, up: new V3(0, side, 0), t0: 0, t1: 0.55f, side: side);
                    Add(mid, 4.6f, tip, 2.0f, Part.fin, k: 2.0f, up: new V3(0, side, 0), t0: 0.55f, t1: 1, side: side);
                } else {
                    Part wingPart = s.animal == Animal.owl ? Part.plume : Part.body;
                    var shoulder = pose.chest + new V3(-1, side * (cr * 0.72f), 3);
                    var mid = V3.Mix(pose.chest, pose.hip, 0.55f) + new V3(0, side * (hr * 0.86f), 1 + flap);
                    var tip = pose.hip + new V3(-9, side * (hr * 0.62f), -1 + flap * 1.4f);
                    Add(shoulder, 7.2f, mid, 6.0f, wingPart, k: 4, up: new V3(0, side, 0), t0: 0, t1: 0.55f, side: side);
                    Add(mid, 6.0f, tip, 2.4f, wingPart, k: 2.5f, up: new V3(0, side, 0), t0: 0.55f, t1: 1, side: side);
                }
            }
        }
        // Tail
        var tp = pose.hip + pose.tailBase; var el = pose.tailUp; var sd = pose.tailSide;
        if (bones) { tailBones.Add(Flat(pose.hip)); tailBones.Add(Flat(tp)); }
        var tailKind = s.resolvedTail;
        var shortTail = tailKind == TailKind.puff;
        if (shortTail) {
            var n = pose.hip + new V3(-hr * 0.95f, 0, 4);
            float pr = (s.animal == Animal.panda ? 6.2f : 7) * s.tail;
            Add(n, pr, n + new V3(-1, 0, 1), pr, s.animal == Animal.bunny ? Part.white : Part.tail, k: 1);
        } else if (s.animal.isFish()) {
            // A fish ends in a broad fan-shaped caudal fin, not a tapering tail.
            // The peduncle sweeps with the swimming wave and the fan follows it.
            var rootPoint = pose.hip + pose.tailBase;
            var sway = sin(time * 4.2f) * 5.5f;
            float spread = 26 * s.tail * (1 - pose.tuck * 0.3f);
            var len = 30 * s.tail * (1 - pose.tuck * 0.4f);
            // Peduncle: the narrow wrist of the tail.
            var ped = rootPoint + new V3(-8, sway * 0.5f, 1);
            Add(rootPoint, 7 * s.chub, ped, 5 * s.chub, Part.tail, k: 3);
            // Upper and lower lobes of the fan, plus a central ray filling the middle.
            Add(ped, 5 * s.chub, ped + new V3(-len, sway * 1.5f, spread), 2.4f, Part.fin, k: 2, up: new V3(0, 0, 1));
            Add(ped, 5 * s.chub, ped + new V3(-len * 0.94f, sway * 1.2f, -spread * 0.85f), 2.4f, Part.fin, k: 2, up: new V3(0, 0, 1));
            Add(ped, 5 * s.chub, ped + new V3(-len * 1.04f, sway * 1.7f, spread * 0.1f), 2.6f, Part.fin, k: 2, up: new V3(0, 0, 1));
            tailPts.Add((ped + new V3(-len, sway * 1.5f, spread), 2.4f, 1));
            if (bones) tailBones.Add(Flat(ped + new V3(-len, sway * 1.5f, spread)));
        } else if (s.animal == Animal.shark) {
            // Iconic asymmetric crescent shark tail: taller swept upper lobe, shorter lower lobe, crisp fork.
            var rootPoint = pose.hip + new V3(-hr * 0.65f, 0, 1);
            var sway = sin(time * 4.6f) * 5.8f;
            var len = 30 * s.tail;
            var spread = 26 * s.tail;
            var ped = rootPoint + new V3(-15, sway * 0.55f, 0.5f);
            Add(rootPoint, 11.5f * s.chub, ped, 4.6f * s.chub, Part.tail, k: 4);
            var uMid = ped + new V3(-len * 0.55f, sway * 1.15f, spread * 0.68f);
            var uTip = ped + new V3(-len * 1.18f, sway * 1.65f, spread * 1.22f);
            Add(ped, 4.8f * s.chub, uMid, 3.6f, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
            Add(uMid, 3.6f, uTip, 1.0f, Part.fin, k: 1.5f, up: new V3(0, 0, 1));
            var lMid = ped + new V3(-len * 0.48f, sway * 1.05f, -spread * 0.48f);
            var lTip = ped + new V3(-len * 0.88f, sway * 1.4f, -spread * 0.85f);
            Add(ped, 4.4f * s.chub, lMid, 3.2f, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
            Add(lMid, 3.2f, lTip, 1.0f, Part.fin, k: 1.5f, up: new V3(0, 0, 1));
            tailPts.Add((uTip, 1.0f, 1));
            if (bones) tailBones.Add(Flat(ped)); if (bones) tailBones.Add(Flat(uTip));
        } else if (s.animal == Animal.dolphin) {
            // Horizontal crescent dolphin flukes (spread LEFT-RIGHT in Y, distinct from shark's vertical tail!)
            var rootPoint = pose.hip + new V3(-hr * 0.65f, 0, 1);
            var bob = sin(time * 5.0f) * 5.5f;
            var len = 24 * s.tail;
            var spread = 24 * s.tail;
            var ped = rootPoint + new V3(-16, 0, bob * 0.45f);
            Add(rootPoint, 11.0f * s.chub, ped, 4.4f * s.chub, Part.tail, k: 4);
            foreach (var side in Sides) {
                var mid = ped + new V3(-len * 0.45f, side * spread * 0.55f, bob * 0.85f);
                var tip = ped + new V3(-len, side * spread, bob * 1.2f);
                Add(ped, 4.5f, mid, 3.8f, Part.fin, k: 2.2f, up: new V3(0, 0, 1));
                Add(mid, 3.8f, tip, 1.2f, Part.fin, k: 1.5f, up: new V3(0, 0, 1));
            }
            if (bones) tailBones.Add(Flat(ped)); if (bones) tailBones.Add(Flat(ped + new V3(-len, 0, bob)));
        } else if (s.animal == Animal.turtle) {
            var rootPoint = pose.hip + new V3(-hr * 0.85f, 0, -2);
            Add(rootPoint, 4.2f, rootPoint + new V3(-9 * s.tail, 0, -2), 1.4f, Part.tail, k: 2);
            if (bones) tailBones.Add(Flat(rootPoint + new V3(-9 * s.tail, 0, -2)));
        } else if (s.animal == Animal.seal) {
            // Tapered rear body ending in two flat, tucked horizontal hind flippers with a cute V-notch.
            var rootPoint = pose.hip + new V3(-hr * 0.55f, 0, -2);
            var wag = sin(time * 3.0f) * 2.5f + pose.tailSide * 8;
            var ped = rootPoint + new V3(-12, wag * 0.5f, -2);
            Add(rootPoint, 12.0f * s.chub, ped, 6.2f * s.chub, Part.body, k: 5);
            var len = 18 * s.tail;
            foreach (var side in Sides) {
                var mid = ped + new V3(-len * 0.52f, side * 5.2f + wag, -1.5f);
                var tip = ped + new V3(-len, side * 9.5f + wag * 1.2f, -2.5f);
                Add(ped, 4.6f, mid, 4.2f, Part.fin, k: 2.0f, up: new V3(0, 0, 1));
                Add(mid, 4.2f, tip, 2.4f, Part.fin, k: 1.8f, up: new V3(0, 0, 1));
            }
            if (bones) tailBones.Add(Flat(ped)); if (bones) tailBones.Add(Flat(ped + new V3(-len, wag, -2)));
        } else if (s.animal.isCrab()) {
            // A crab has no tail: the body ends in a tiny tucked abdomen nub.
            var rootPoint = pose.hip + new V3(-hr * 0.80f, 0, -1);
            Add(rootPoint, 5.0f * s.chub, rootPoint + new V3(-5, 0, -2), 3.2f * s.chub, Part.body, k: 3);
            if (bones) tailBones.Add(Flat(rootPoint + new V3(-5, 0, -2)));
        } else if (s.animal == Animal.pig) {
            // A tightly curled pig tail: a small spiral of three links.
            var rootPoint = pose.hip + new V3(-hr * 0.82f, 0, 2);
            var q = rootPoint;
            for (int i = 0; i < 3; i++) {
                var a = (float)(i) * 1.9f;
                var r = 3.4f - (float)(i) * 0.7f;
                var nq = rootPoint + new V3(-2.5f - (float)(i) * 1.4f, sin(a) * r * 0.9f, 4 + cos(a) * r);
                Add(q, 2.4f - (float)(i) * 0.4f, nq, 2.0f - (float)(i) * 0.4f, Part.tail, k: 1.2f);
                q = nq;
            }
            if (bones) tailBones.Add(Flat(q));
        } else if (s.animal.isCrab()) {
            // A crab has no tail: the body ends in a tiny tucked abdomen nub.
            var rootPoint = pose.hip + new V3(-hr * 0.80f, 0, -1);
            Add(rootPoint, 5.0f * s.chub, rootPoint + new V3(-5, 0, -2), 3.2f * s.chub, Part.body, k: 3);
            if (bones) tailBones.Add(Flat(rootPoint + new V3(-5, 0, -2)));
        } else if (s.animal == Animal.pig) {
            // A tightly curled pig tail: a small spiral of three links.
            var rootPoint = pose.hip + new V3(-hr * 0.82f, 0, 2);
            var q = rootPoint;
            for (int i = 0; i < 3; i++) {
                var a = (float)(i) * 1.9f;
                var r = 3.4f - (float)(i) * 0.7f;
                var nq = rootPoint + new V3(-2.5f - (float)(i) * 1.4f, sin(a) * r * 0.9f, 4 + cos(a) * r);
                Add(q, 2.4f - (float)(i) * 0.4f, nq, 2.0f - (float)(i) * 0.4f, Part.tail, k: 1.2f);
                q = nq;
            }
            if (bones) tailBones.Add(Flat(q));
        } else if (s.animal.isBird()) {
            var rootPoint = pose.hip + new V3(-hr * 0.75f, 0, 2);
            var sway = sin(time * 3.0f) * 1.2f;
            if (s.animal == Animal.rooster) {
                // Layered sickle tail: feathers sweep up and back, arch over, then droop forward.
                Add(rootPoint, 6.2f * s.chub, rootPoint + new V3(-7, 0, 4), 4.2f * s.chub, Part.plume, k: 2.5f);
                var feathers = new (float, float, float, float)[] { (0, 22, 42, 30), (3.2f, 20, 36, 26), (-3.2f, 20, 36, 26), (6.2f, 17, 28, 20), (-6.2f, 17, 28, 20) };
                foreach (var f in feathers) {
                    var sy = f.Item1; var back = f.Item2; var up = f.Item3; var droop = f.Item4;
                    var root = rootPoint + new V3(-2, sy * 0.25f, 1);
                    var mid = rootPoint + new V3(-back * 0.85f, sy * 0.7f + sway, up * 0.55f);
                    var crestP = rootPoint + new V3(-back * 1.05f, sy + sway, up);
                    var tip = rootPoint + new V3(-back * 1.35f, sy * 1.2f + sway, up - droop);
                    Add(root, 2.1f, mid, 1.9f, Part.plume, k: 0.8f, up: new V3(0, 0, 1));
                    Add(mid, 1.9f, crestP, 1.5f, Part.plume, k: 0.7f, up: new V3(0, 0, 1));
                    Add(crestP, 1.5f, tip, 0.55f, Part.plume, k: 0.6f, up: new V3(0, 0, 1));
                }
            } else if (s.animal == Animal.penguin) {
                // Cute stubby black penguin tail
                Add(rootPoint + new V3(2, 0, -3), 5.5f, rootPoint + new V3(-9, 0, -5), 2.2f, Part.fin, k: 2.5f);
            } else if (s.animal == Animal.owl) {
                // Compact rounded owl tail feathers
                foreach (var f in new float[] { (float)(-1), 0, 1 }) {
                    Add(rootPoint + new V3(-1, f * 2.5f, -2), 3.8f, rootPoint + new V3(-12, f * 5.0f, -5), 2.0f, Part.plume, k: 2.0f, up: new V3(0, 0, 1));
                }
            } else {
                // Goose: shortTail, slightly upturned tail.
                Add(rootPoint, 6.5f * s.chub, rootPoint + new V3(-9, 0, 3), 4.5f * s.chub, Part.plume, k: 3);
                foreach (var f in new float[] { (float)(-1), -0.5f, 0, 0.5f, 1 }) {
                    Add(rootPoint + new V3(-6, 0, 2), 3.4f, rootPoint + new V3(-17 + abs(f) * 2, f * 6.5f, 7 + (1 - abs(f)) * 1.5f), 1.6f, Part.plume, k: 2, up: new V3(0, 0, 1));
                }
            }
            if (bones) tailBones.Add(Flat(rootPoint + new V3(-16, 0, 6)));
        } else {
            var dino = tailKind == TailKind.dino;
            var n = 18; var seg = 60 * s.tail * (dino ? 1.12f : 1) * (1 - pose.tuck * 0.55f) / (float)(n);
            var squirrel = s.animal.isSquirrel();
            if (dino) { el = min(el, 0.42f); }  // a heavy tail carried out behind, not curled up
            tailPts.Add((tp, dino ? 12.5f * s.chub : 6, 0));
            for (int i = 0; i < n; i++) {
                if (dino) { el += (0.02f - el) * 0.22f; }
                var dir = new V3(-cos(el) * cos(sd), cos(el) * sin(sd), sin(el));
                var q = tp + dir * seg;
                if (!rolling) { q.z = max(q.z, dino ? 5.5f : 4.5f); }
                var t0 = (float)(i) / (float)(n); var t1 = (float)(i + 1) / (float)(n);
                float rad(float t) {
                    if (dino) { return (12.5f - 10.6f * pow(t, 0.85f)) * s.chub + (t == 0 ? 0.6f : 0); }
                    // A squirrel's tail is one huge plume: it stays thick from the rootPoint to the tip.
                    if (squirrel) { return (11.5f - 4.2f * t) * max(s.fluff, 2.2f) * 0.62f + (t == 0 ? 0.8f : 0); }
                    var thin = 5.2f - 2.2f * t;
                    var bushy = tailKind == TailKind.ringed ? max(s.fluff, 2.2f) : s.fluff;
                    return thin + (bushy - 1) * 4.2f * sin(PI * min(1, 0.12f + t * 0.86f)) + (t == 0 ? 0.8f : 0);
                }
                Add(tp, rad(t0), q, rad(t1), Part.tail, k: i == 0 ? 7 : 1.5f, up: new V3(-1, 0, 0), t0: t0, t1: t1);
                tp = q; if (bones) tailBones.Add(Flat(q)); tailPts.Add((q, rad(t1), t1));
                // Curls more towards the tip, with a slow wave running down it.
                var u = (float)(i) / (float)(n - 1); var share = 7 / (float)(n) * (0.55f + 0.9f * u);
                el += pose.tailCurl * 1.16f * share; sd += (pose.tailSideCurl + pose.tailWave * sin(time * 3.2f - u * 3.4f)) * share;
            }
        }

        // Dorsal fin: a soft triangular sail on fish, or a tall swept-back triangular fin on sharks.
        if (s.animal.isFish()) {
            var rootPoint = V3.Mix(pose.hip, pose.chest, 0.40f);
            var r = mix(hr, cr, 0.40f);
            var root = rootPoint + dorsal * r * 0.80f;
            float h = 24 * s.ears;
            Add(root, 10 * s.ears, root + dorsal * h, 2.0f, Part.fin, k: 3.5f, up: new V3(0, 1, 0));
        } else if (s.animal == Animal.shark) {
            var rootPoint = V3.Mix(pose.hip, pose.chest, 0.50f);
            var r = mix(hr, cr, 0.50f);
            var leadRoot = rootPoint + new V3(7, 0, 0) + dorsal * (r * 0.65f);
            var trailRoot = rootPoint + new V3(-8, 0, 0) + dorsal * (r * 0.62f);
            float h = 31 * s.ears;
            var peak = rootPoint + new V3(-10 * s.ears, 0, 0) + dorsal * (r * 0.65f + h);
            var mid = V3.Mix(leadRoot, peak, 0.52f) + new V3(2, 0, 0);
            Add(leadRoot, 8.2f * s.ears, mid, 5.2f * s.ears, Part.fin, k: 3.0f, up: new V3(0, 1, 0));
            Add(mid, 5.2f * s.ears, peak, 1.3f * s.ears, Part.fin, k: 1.8f, up: new V3(0, 1, 0));
            Add(trailRoot, 6.0f * s.ears, mid, 4.4f * s.ears, Part.fin, k: 2.8f, up: new V3(0, 1, 0));
            var d2 = pose.hip + new V3(-4, 0, hr * 0.68f);
            Add(d2, 3.6f, d2 + new V3(-6, 0, 7.5f), 1.0f, Part.fin, k: 1.5f, up: new V3(0, 1, 0));
        } else if (s.animal == Animal.dolphin) {
            // Graceful curved falcate dolphin dorsal fin
            var rootPoint = V3.Mix(pose.hip, pose.chest, 0.45f);
            var r = mix(hr, cr, 0.45f);
            var root = rootPoint + new V3(2, 0, 0) + dorsal * (r * 0.68f);
            var mid = rootPoint + new V3(-4 * s.ears, 0, 0) + dorsal * (r * 0.68f + 13 * s.ears);
            var tip = rootPoint + new V3(-14 * s.ears, 0, 0) + dorsal * (r * 0.68f + 20 * s.ears);
            Add(root, 6.8f * s.ears, mid, 4.2f * s.ears, Part.fin, k: 3.0f, up: new V3(0, 1, 0));
            Add(mid, 4.2f * s.ears, tip, 1.3f * s.ears, Part.fin, k: 2.0f, up: new V3(0, 1, 0));
        }

        // Select by attachment, since beaks and feet, for example, share the same material.
        if (portrait) frame.prims = frame.prims.GetRange(headStart, headEnd - headStart);
        return R;
    }

    RigFrame Finish(Style s, EyeMode eyes, float spinner, float time, float shadow, bool bones, float wind, bool portrait, float R)
    {
        var tailKind = s.resolvedTail;
        // Crests:锯齿背刺, stegosaur plates, triceratops frill and horns.
        var crest = s.resolvedCrest;
        if (crest != Crest.none && (!portrait || crest == Crest.frill)) {
            var sideAxis = new V3(0, 1, 0);
            (V3 p, V3 up, float r) backAt(float t) {
                var c = V3.Mix(pose.hip, pose.chest, t);
                var r = mix(hr, cr, t);
                return (c + dorsal * r * 0.86f, dorsal, r);
            }
            switch (crest) {
            case Crest.spikes: {
                var small = s.animal == Animal.pinkdino;
                var count = 7;
                for (int i = 0; i < count; i++) {
                    var t = 0.02f + (float)(i) / (float)(count - 1) * 0.98f;
                    var b = backAt(t);
                    float h = (small ? 6.5f : 9.5f) * (0.75f + 0.25f * sin(PI * t));
                    var rootPoint = b.p - b.up * 1.5f;
                    Add(rootPoint, (small ? 3.0f : 3.8f), rootPoint + b.up * h - axis * h * 0.35f, 0.5f, Part.spike, k: 0.6f, up: sideAxis);
                }
                // Spikes continue down the tail.
                for (int i = 2; i < tailPts.Count - 1; i += 2) {
                    var tp0 = tailPts[i];
                    float h = (small ? 5.5f : 8) * (1 - tp0.t * 0.7f);
                    var rootPoint = tp0.p + new V3(0, 0, tp0.r * 0.8f);
                    Add(rootPoint, small ? 2.4f : 3.0f, rootPoint + new V3(-h * 0.3f, 0, h), 0.4f, Part.spike, k: 0.5f, up: sideAxis);
                }
                // Small neck spikes up to the head.
                for (int i = 0; i < 2; i++) {
                    var c = V3.Mix(pose.chest, pose.head, 0.25f + (float)(i) * 0.3f);
                    Add(c + dorsal * cr * 0.6f, 2.6f, c + dorsal * (cr * 0.6f + (small ? 4.5f : 6.5f)) - axis * 2, 0.4f, Part.spike, k: 0.5f, up: sideAxis);
                }
                break;
            }
            case Crest.plates: {
                var count = 6;
                for (int i = 0; i < count; i++) {
                    var t = 0.0f + (float)(i) / (float)(count - 1) * 1.0f;
                    var b = backAt(t);
                    float h = 25 * (0.6f + 0.4f * sin(PI * (0.15f + 0.8f * t)));
                    foreach (var side in Sides) {
                        var rootPoint = b.p - b.up * 2 + sideAxis * side * 3.2f - axis * (float)(i % 2) * 1.5f;
                        var tip = rootPoint + b.up * h - axis * 1.5f + sideAxis * side * 1.2f;
                        Add(rootPoint, 7.0f, tip, 1.2f, Part.plate, k: 0.4f, up: sideAxis);
                    }
                }
                for (int i = 3; i < tailPts.Count - 2; i += 3) {
                    var q = tailPts[i];
                    foreach (var side in Sides) {
                        var rootPoint = q.p + new V3(0, side * 2.2f, q.r * 0.75f);
                        Add(rootPoint, 4.6f, rootPoint + new V3(-1, side * 0.6f, 13 * (1 - q.t * 0.5f)), 0.9f, Part.plate, k: 0.4f, up: sideAxis);
                    }
                }
                // Tail-end thagomizer spikes.
                if (tailPts.Count > 0) {
                    var last = tailPts[tailPts.Count - 1];
                    foreach (var side in Sides) {
                        Add(last.p, 1.8f, last.p + new V3(-7, side * 5, 4), 0.4f, Part.spike, k: 0.3f, up: sideAxis);
                    }
                }
                break;
            }
            case Crest.frill: {
                // Fan-shaped neck shield behind the skull.
                var root = H(-8, 0, 1);
                var rays = 11;
                for (int i = 0; i < rays; i++) {
                    var a = -0.22f * PI + (float)(i) / (float)(rays - 1) * 1.44f * PI;
                    float reach = 21 + 7 * sin((float)(i) / (float)(rays - 1) * PI);
                    var tip = root - F * 6 + L * cos(a) * reach + U * (sin(a) * reach * 0.95f + 3);
                    Add(root, 10, tip, 5.0f, Part.frill, k: 8, up: F);
                }
                // Scalloped bumps along the frill rim.
                for (int i = 0; i < 7; i++) {
                    var a = 0.05f * PI + (float)(i) / 6 * 0.9f * PI;
                    float reach = 27 + 6 * sin((float)(i) / 6 * PI);
                    var tip = root - F * 6 + L * cos(a) * reach + U * (sin(a) * reach * 0.95f + 3);
                    Add(tip, 3.4f, tip - F * 0.5f, 3.2f, Part.horn, k: 1.5f, up: F);
                }
                // Two brow horns and one nose horn.
                foreach (var side in Sides) {
                    Add(H(4, side * 6.5f, 8), 3.8f, H(14, side * 9.5f, 27), 0.6f, Part.horn, k: 0.5f, up: F);
                }
                Add(H(16, 0, -3), 3.4f, H(22, 0, 7), 0.5f, Part.horn, k: 0.5f, up: F);
                break;
            }
            }
        }

        // Portraits have no torso. Anchor the collar just below the chin using the skull radius.
        var neckBase = portrait ? pose.head - new V3(0.3f, 0, 1.7f) * frame.prims[0].a.w : pose.chest;
        var neckScale = portrait ? frame.prims[0].a.w / 18 : max(s.chub, hs);
        switch (s.accessory) {
        case Accessory.none: break;
        case Accessory.collar: case Accessory.bow: {
            var n = V3.Mix(neckBase, pose.head, 0.42f); var f = Unit(pose.head - neckBase);
            var fw = Unit(new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)); var r = 12.6f * neckScale;
            var prev = n + fw * r * 0.9f;
            for (int i = 1; i <= 10; i++) {
                var a = (float)(i) / 10 * 2 * PI; var q = n + (fw * cos(a) * 0.9f + new V3(0, 1, 0) * sin(a)) * r;
                Add(prev, 2.6f, q, 2.6f, Part.acc, k: 0); prev = q;
            }
            var c = n + fw * (r + 2.5f) - f * 1;
            if (s.accessory == Accessory.collar) { Add(c - f * 2.5f, 4, c - f * 3, 4, Part.white, k: 0); }
            else {
                foreach (var y in Sides) { Add(c + new V3(0, y * 1, 0), 1.6f, c + new V3(0, y * 8.5f, 0) + f * 0.5f, 5, Part.acc, k: 0); }
                Add(c + fw * 2, 2.6f, c + fw * 2, 2.5f, Part.white, k: 0);
            }
            break;
        }
        case Accessory.cape: {
            // Three soft strands from the shoulders, close enough to read as one cloth.
            var back = Unit(pose.hip - pose.chest); var n = V3.Mix(pose.chest, pose.head, 0.3f);
            if (!portrait) foreach (var y in new float[] { (float)(0), -1, 1 }) {
                var flap = sin(time * (4 + 13 * wind) + y * 1.3f) * (0.6f + 4.4f * wind);
                var a = n + new V3(-3, y * 7, 3); var b = V3.Mix(pose.chest, pose.hip, 0.55f) + dorsal * (hr + 1.5f + 5 * wind) + new V3(0, y * 9, flap * 0.4f);
                var c = pose.hip + dorsal * (hr + 0.5f + 9 * wind) + back * (6 + 10 * wind) + new V3(0, y * 12, flap);
                var d = c + V3.Mix(new V3(-5, y * 2, -14), new V3(-19, y * 3, 3) + new V3(0, 0, -flap * 1.7f), wind);
                if (!rolling) { c.z = max(c.z, 7); d.z = max(d.z, 5); }
                Add(a, 5, b, 5.5f, Part.acc, k: 3); Add(b, 5.5f, c, 6, Part.acc, k: 3); Add(c, 6, d, 5, Part.acc, k: 3);
            }
            var f = Unit(pose.head - neckBase); var fw = Unit(new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)); var r = 12.4f * neckScale; var o = V3.Mix(neckBase, pose.head, 0.4f);
            var prev = o + fw * r * 0.9f;
            for (int i = 1; i <= 10; i++) { var g = (float)(i) / 10 * 2 * PI; var q = o + (fw * cos(g) * 0.9f + new V3(0, 1, 0) * sin(g)) * r; Add(prev, 2.8f, q, 2.8f, Part.acc, k: 0); prev = q; }
            break;
        }
        case Accessory.santa: {
            var tilt = sin(time * 2) * 2;
            var prev = H(1, 12.5f, 14.5f);
            for (int i = 1; i <= 10; i++) { var a = (float)(i) / 10 * 2 * PI; var q = H(1 + 10 * -sin(a), 12.5f * cos(a), 14.5f); Add(prev, 3.6f, q, 3.6f, Part.white, k: 0); prev = q; }
            Add(H(0, 0, 17), 11.5f, H(-5, 4, 33), 5.5f, Part.acc, k: 0);
            Add(H(-5, 4, 33), 5.5f, H(-12, 14 + tilt, 34), 2.6f, Part.acc, k: 1);
            Add(H(-13, 18 + tilt, 30), 4.8f, H(-13, 18 + tilt, 30.1f), 4.8f, Part.white, k: 0);
            break;
        }
        }

        // Face frame, colours and switches for the shader
        var hc = Proj(World(H(1.2f, 0, 0)));
        var furC = Style.Vec(s.fur); var lum = furC.x * 0.3f + furC.y * 0.59f + furC.z * 0.11f;
        frame.u.headC = new V4(hc, R);
        frame.u.headF = new V4(ViewDir(F), 0); frame.u.headL = new V4(ViewDir(L), 0); frame.u.headU = new V4(ViewDir(U), 0);
        frame.u.fur = furC; frame.u.fur2 = Style.Vec(s.fur2); frame.u.eye = Style.Vec(s.eye); frame.u.pupil = Style.Vec(s.pupil);
        frame.u.outline = Style.Vec(s.outline); frame.u.inner = Style.Vec(s.inner); frame.u.acc = Style.Vec(s.accessoryColor);
        var l3 = new V3(furC.x, furC.y, furC.z);
        frame.u.line = new V4(lum < 0.25f ? l3 + (new V3(1, 1, 1) - l3) * 0.26f : l3 * 0.72f, 1);
        frame.u.p1 = new V4((float)(s.pattern), 3.4f * s.outlineWidth, (float)eyes, pose.eyeOpen);
        frame.u.p2 = new V4(pose.mouth, spinner, s.nose ? 1 : 0, s.eyeSize);
        frame.u.p3 = new V4(0.17f * shadow, s.pupilSize, (float)s.animal, 0);
        var tailCode = (float)tailKind - 1;
        var crestCode = (float)crest - 1;
        frame.u.p4 = new V4((float)(s.pattern), tailCode, crestCode, 0);
        frame.u.view.z = (float)(frame.prims.Count); frame.u.view.w = time;
        // Union of every primitive's bounds: pixels outside it can be rejected in one test.
        // The ground shadow is included, otherwise a body-only box would clip the shadow away.
        if (frame.prims.Count == 0) { frame.u.bbox = new V4(0, 0, CanvasW, CanvasH); }
        else {
            var x0 = float.MaxValue; var y0 = float.MaxValue; var x1 = -float.MaxValue; var y1 = -float.MaxValue;
            foreach (var p in frame.prims) {
                x0 = min(x0, p.bb.x); y0 = min(y0, p.bb.y); x1 = max(x1, p.bb.z); y1 = max(y1, p.bb.w);
                var radius = max(p.a.w, p.b.w);
                x0 = min(x0, min(p.sh.x, p.sh.z) - radius); x1 = max(x1, max(p.sh.x, p.sh.z) + radius);
                y0 = min(y0, min(p.sh.y, p.sh.w) - radius); y1 = max(y1, max(p.sh.y, p.sh.w) + radius);
            }
            frame.u.bbox = new V4(x0 - 24, y0 - 24, x1 + 24, y1 + 24);
        }
        frame.head = new V2(hc.x, hc.y);
        var e1 = Flat(H(-4, 13, 38)); var e2 = Flat(H(-4, -13, 38));
        frame.earTop = new V2(hc.x, max(e1.y, e2.y));
        var lead = clamp01((pose.fr.x - pose.fl.x) / 12 + 0.5f);
        frame.paw = Flat(V3.Mix(pose.fl, pose.fr, lead) + new V3(5, 0, -4));
        if (bones) {
            if (tailBones.Count > 0) frame.bones.Add(tailBones.ToArray());
            frame.bones.Add(new V2[] { Flat(pose.hip), Flat(V3.Mix(pose.hip, pose.chest, 0.5f)), Flat(pose.chest), Flat(neckEnd), Flat(pose.head) });
            frame.bones.Add(new V2[] { Flat(pose.head), Flat(H(-2, 9, 14)), Flat(H(-4, 13, 36)) }); frame.bones.Add(new V2[] { Flat(pose.head), Flat(H(-2, -9, 14)), Flat(H(-4, -13, 36)) });
        }
        return frame;
    }
}
