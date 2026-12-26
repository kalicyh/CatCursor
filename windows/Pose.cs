using System;
using System.Runtime.InteropServices;
using static M;

enum Act { idle, walk, run, sit, loading, lieDown, sleep, wake, leftPaw, rightPaw, bothPaws, drag, fall, purr, stretch, meow, roll, scrollStretch, dig, shakeGently, shakeHard, play }
enum EyeMode { open = 0, happy = 1, closed = 2, dizzy = 3 }

static class Acts
{
    public static string Label(this Act a) => Lang.L("move." + a);
    public static readonly Act[] Featured = { Act.idle, Act.walk, Act.run, Act.sit, Act.loading, Act.lieDown, Act.sleep, Act.wake, Act.leftPaw, Act.rightPaw, Act.bothPaws, Act.fall, Act.purr, Act.stretch, Act.meow, Act.roll, Act.scrollStretch, Act.dig, Act.shakeGently, Act.shakeHard };
    public static readonly Act[] QuickBar = { Act.idle, Act.walk, Act.run, Act.sit, Act.lieDown, Act.sleep, Act.leftPaw, Act.bothPaws, Act.meow, Act.purr, Act.dig, Act.shakeHard };
    /// Length of one play; null = lasts as long as the situation does.
    public static float? Duration(this Act a)
    {
        switch (a)
        {
            case Act.leftPaw: case Act.rightPaw: return 0.42f;
            case Act.bothPaws: return 0.5f;
            case Act.fall: return 2.6f;
            case Act.purr: return 2;
            case Act.stretch: return 1.3f;
            case Act.wake: return 0.9f;
            case Act.meow: return 1.1f;
            case Act.shakeGently: return 1.4f;
            case Act.shakeHard: return 2.4f;
            default: return null;
        }
    }
    public static float Cycle(this Act a) => a.Duration() ?? (a switch {
        Act.walk or Act.drag => 0.8f, Act.run => 0.55f,
        Act.roll or Act.scrollStretch => 1.25f, Act.dig => 1.2f, Act.sleep => 3.6f, _ => 2f
    });
}

/// Joint positions in cat space: x forward, y left, z up. Plain floats only, so the springs can walk over the memory.
[StructLayout(LayoutKind.Sequential)]
struct Pose
{
    public V3 hip, chest, head, fl, fr, hl, hr, tailBase;
    public float headYaw, headPitch, headRoll, earBack, tailUp, tailCurl, tailSide, tailSideCurl, rollX, rollY, lift, hipR, chestR, eyeOpen, mouth, tuck, squash, tailWave;

    public static readonly Pose Rest = new Pose {
        hip = new V3(-17, 0, 33), chest = new V3(11, 0, 34), head = new V3(23, 0, 58), fl = new V3(13, 7, 5), fr = new V3(13, -7, 5), hl = new V3(-20, 7.5f, 5), hr = new V3(-20, -7.5f, 5), tailBase = new V3(-11, 0, 7),
        headPitch = 0.24f, tailUp = 0.98f, tailCurl = 0.135f, hipR = 14.5f, chestR = 13.5f, eyeOpen = 1, tailWave = 0.1f };
    static V3 All(float x) => new V3(x, x, x);
    /// How fast each joint follows its target, and how much it swings past (1 = not at all). Loose parts swing most.
    static readonly Pose Speed = new Pose {
        hip = All(1), chest = All(1), head = All(0.82f), fl = All(6), fr = All(6), hl = All(6), hr = All(6), tailBase = All(1),
        headYaw = 0.8f, headPitch = 0.8f, headRoll = 0.7f, earBack = 0.95f, tailUp = 0.55f, tailCurl = 0.42f, tailSide = 0.5f, tailSideCurl = 0.4f,
        rollX = 0.8f, rollY = 0.8f, lift = 1, hipR = 1, chestR = 1, eyeOpen = 2, mouth = 1.4f, tuck = 1.2f, squash = 0.9f, tailWave = 0.6f };
    static readonly Pose Calm = new Pose {
        hip = All(0.68f), chest = All(0.68f), head = All(0.55f), fl = All(1), fr = All(1), hl = All(1), hr = All(1), tailBase = All(1),
        headYaw = 0.6f, headPitch = 0.5f, headRoll = 0.5f, earBack = 0.35f, tailUp = 0.75f, tailCurl = 0.7f, tailSide = 0.5f, tailSideCurl = 0.55f,
        rollX = 0.8f, rollY = 1, lift = 0.8f, hipR = 0.6f, chestR = 0.6f, eyeOpen = 1, mouth = 0.7f, tuck = 1, squash = 0.34f, tailWave = 1 };

    /// Moves `a` towards `goal` as if every joint hung on a spring.
    public static unsafe void Spring(ref Pose a, ref Pose v, Pose goal, float rate, float dt)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 240)); float h = dt / steps;
        Pose speed = Speed, calm = Calm;
        fixed (Pose* pa = &a, pv = &v)
        {
            float* x = (float*)pa, u = (float*)pv, g = (float*)&goal, s = (float*)&speed, c = (float*)&calm;
            for (int i = 0; i < sizeof(Pose) / 4; i++)
            {
                float w = rate * s[i];
                for (int n = 0; n < steps; n++) { u[i] = (u[i] + w * w * h * (g[i] - x[i])) / (1 + 2 * c[i] * w * h); x[i] += u[i] * h; }
            }
        }
    }
}

/// Turns "what the cat is doing" into a pose, blending smoothly between moves.
sealed class Animator
{
    public Act act = Act.idle;
    public float t, time;
    public Pose pose = Pose.Rest;
    Pose motion;                    // how fast every joint is moving
    public float turnRate, push;    // set by the follower: turning speed, and speeding up (+) or braking (-)
    public float heading = -2.3f;   // ground angle; 0 = right, -pi/2 = towards the viewer
    public float speed;
    float cycles, drift;
    const float stanceShare = 0.55f;
    public float phase;             // walk cycle
    public float gait = 1.3f;       // cycles per second, set by the follower
    public bool held;               // button still down: keep the paw on the ground
    public float rollAngle, rollSpeed = 5, loudness = 0.7f;
    public Animal animal;
    public float wind { get; private set; }
    float capeLift => act == Act.run ? 1 : act == Act.walk || act == Act.drag ? 0.45f : act == Act.fall ? 0.7f : 0;
    bool isBird => animal.isBird();
    bool isFish => animal == Animal.fish;
    bool isShark => animal == Animal.shark;
    bool isDolphin => animal == Animal.dolphin;
    bool isSeal => animal == Animal.seal;
    bool isTurtle => animal == Animal.turtle;
    bool birdIsPenguin => animal == Animal.penguin;
    bool birdIsOwl => animal == Animal.owl;
    bool isCrab => animal == Animal.crab;
    bool isFrog => animal == Animal.frog;
    bool isSquirrel => animal == Animal.squirrel;
    bool isGiraffe => animal == Animal.giraffe;
    bool isGoose => animal == Animal.goose;
    float blinkAt = 2, twitchAt = 3;

    public Plaything toys = Plaything.yarn, toy = Plaything.yarn;
    public float toyTime, toyShow;
    public bool finished => act.Duration() is float d && t >= d;

    public void play(Act a, bool restart = false)
    {
        if (a == act && !restart) return;
        // A kick of squash and stretch sells the change of move.
        if (act == Act.run && (a == Act.idle || a == Act.walk) || act == Act.roll) motion.squash -= 2.6f;
        else if (a == Act.run) motion.squash -= 1.6f;
        else if (a == Act.sit || a == Act.sleep || a == Act.lieDown) motion.squash -= 1.4f;
        else if (a == Act.meow || a == Act.purr || a == Act.shakeGently) motion.squash += 1.8f;
        else if (a == Act.bothPaws || a == Act.scrollStretch) motion.squash += 2.4f;
        else if (a == Act.stretch || a == Act.wake || a == Act.dig) motion.squash += 1;
        act = a; t = 0;
        if (a == Act.roll) rollAngle = 0;
        if (a == Act.play) toy = toys.Pick();
    }
    public void seek(float x) { t = x; toyTime = x; toyShow = act == Act.play ? 1 : 0; time = x; cycles = x * gait; phase = frac(cycles); wind = capeLift; rollAngle = x * rollSpeed; pose = target(); motion = default; }

    public void step(float dt)
    {
        time += dt;
        wind += (capeLift - wind) * (1 - (float)Math.Exp(-7 * dt));
        // While the button is held, freeze the tap at the moment of contact.
        if (held && (act == Act.leftPaw || act == Act.rightPaw || act == Act.bothPaws) && t > 0.16f) t = 0.16f; else t += dt;
        if (act.Duration() is float d && t > d) t = d;
        if (act == Act.play) toyTime = t;
        toyShow += ((act == Act.play ? 1 : 0) - toyShow) * (1 - (float)Math.Exp(-(act == Act.play ? 9 : 16) * dt));
        if (speed > 0 && (act == Act.walk || act == Act.run || act == Act.drag)) {
            bool running = act == Act.run;
            gait = clamp(max(gait, speed / (running ? 72 : 40)), running ? 2 : 1.1f, running ? 12 : 9);
        }
        drift = speed > 0 ? speed / max(0.2f, gait) : 0;
        cycles += gait * dt;
        phase = frac(cycles);
        if (act == Act.roll) rollAngle += rollSpeed * dt;
        if (time > blinkAt + 0.16f) blinkAt = time + (float)random(1.8, 4.5);
        if (time > twitchAt + 0.25f) twitchAt = time + (float)random(2.5, 6);
        float rate = 19;
        switch (act)
        {
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: case Act.dig: rate = 46; break;
            case Act.walk: case Act.run: case Act.drag: case Act.roll: case Act.shakeGently: case Act.shakeHard: rate = 34; break;
            case Act.play: rate = 24; break;
            case Act.sleep: case Act.sit: case Act.loading: case Act.lieDown: rate = 11; break;
        }
        // Whole-body rotations wrap, so unwind them before blending back.
        if (act != Act.roll && abs(pose.rollY) > PI) { pose.rollY = wrapAngle(pose.rollY); motion.rollY = 0; }
        var goal = target();
        Pose.Spring(ref pose, ref motion, goal, rate, min(dt, 0.05f));
        if (act == Act.roll) { pose.rollY = goal.rollY; motion.rollY = 0; }
        pose.squash = clamp(pose.squash, -0.22f, 0.22f); pose.eyeOpen = clamp01(pose.eyeOpen); pose.mouth = max(0, pose.mouth); pose.tuck = clamp01(pose.tuck);
        pose.earBack = clamp(pose.earBack, -0.15f, 1);
        if (act != Act.roll) { pose.tailUp = max(-0.35f, pose.tailUp); pose.tailCurl = max(-0.12f, pose.tailCurl); }
    }

    public EyeMode eyes
    {
        get
        {
            switch (act)
            {
                case Act.sleep: return t > 0.8f ? EyeMode.closed : EyeMode.open;
                case Act.purr: case Act.meow: case Act.shakeGently: return EyeMode.happy;
                case Act.fall: case Act.shakeHard: return EyeMode.dizzy;
                case Act.play: return toy.Happy(t) ? EyeMode.happy : EyeMode.open;
                case Act.wake: return t < 0.55f ? EyeMode.closed : EyeMode.open;
                case Act.stretch: return t > 0.35f && t < 0.95f ? EyeMode.closed : EyeMode.open;
                default: return EyeMode.open;
            }
        }
    }
    /// Extra turn on top of the heading (spinning, turning while purring).
    public float spin => act == Act.purr ? smooth(t / 2) * 2 * PI : act == Act.fall ? smooth(t / 0.8f) * 4 * PI : act == Act.shakeHard && t < 0.65f ? sin(t * 28) * 0.45f : 0;
    float viewSide => cos(heading) <= 0 ? 1 : -1;

    static V3 legStep(float offset, float stride, float stance, float lift) {
        if (stride <= 0) return default;
        float u = frac(offset);
        if (u < stance) return new V3(-stride * u, 0, 0);
        float q = (u - stance) / max(0.05f, 1 - stance);
        return new V3(-stride * stance * (1 - smooth(q)), 0, lift * sin(PI * q));
    }

    float stanceOf(float reach) {
        float stride = speed / max(0.2f, gait);
        return stride > 0 ? min(stride * stanceShare, reach) / stride : stanceShare;
    }

    V3 foot(float p0, float lift, float reach, float cycles = 1) {
        float p = frac(p0);
        float footStride = speed / max(0.2f, gait) / max(0.05f, cycles);
        float travel = speed > 0 ? min(footStride * stanceShare, max(reach, footStride)) : reach;
        float stance = footStride > 0 ? travel / footStride : stanceShare;
        if (p < stance) return new V3(travel * (0.5f - p / max(0.02f, stance)), 0, 0);
        float q = (p - stance) / max(0.05f, 1 - stance);
        return new V3(-travel * 0.5f + travel * smooth(q), 0, lift * sin(PI * q));
    }

    static readonly float[] PawOffsets = { 0, 0.5f, 0.58f, 0.08f };
    float flightLift(float stance, float maxLift) {
        if (stance >= 0.99f) return 0;
        float lastPlant = 0, nextPlant = 1;
        foreach (float offset in PawOffsets) {
            float c = frac(phase + offset);
            if (c < stance) return 0;
            lastPlant = max(lastPlant, stance - c);
            nextPlant = min(nextPlant, 1 - c);
        }
        float gap = nextPlant - lastPlant;
        if (gap <= 0.0001f) return 0;
        float u = -lastPlant / gap;
        return u > 0 && u < 1 ? maxLift * sin(PI * u) : 0;
    }

    float groundDrift() => drift;

    Pose target() {
        var p = bodyPose();
        if (act != Act.play) return p;
        if (isFish || isShark || isDolphin || isSeal || isTurtle || isCrab || isBird || isFrog || isGiraffe) {
            var spot = toy.At(t).p;
            p.headYaw += spot.y * 0.022f;
            p.headPitch += (spot.z - p.head.z) * 0.006f;
            p.head.x += 3 * sin(t * 6);
            p.lift += max(0, spot.z - 26) * 0.25f;
        } else toy.Pose(ref p, t);
        if (time > blinkAt) p.eyeOpen = 0;
        if (time > twitchAt) p.earBack += 0.3f;
        return p;
    }

    Pose bodyPose() {
        if (isFish || isShark || isDolphin) { return fishTarget(); }
        if (isSeal) { return sealTarget(); }
        if (isTurtle) { return turtleTarget(); }
        if (isCrab) { return crabTarget(); }
        if (isFrog) { return frogTarget(); }
        if (isSquirrel) { return squirrelTarget(); }
        if (isGiraffe) { return giraffeTarget(); }
        if (isBird) { return birdTarget(); }
        if (animal.Profile() is SpeciesProfile catalogProfile) { return catalogTarget(catalogProfile); }
        var p = Pose.Rest;
        var breathe = sin(time * 2.4f);
        switch (act) {
        case Act.idle: case Act.purr: case Act.meow: case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            p.head.z += breathe * 0.7f; p.chest.z += breathe * 0.4f;
            p.tailUp += sin(time * 1.7f) * 0.14f; p.tailCurl += sin(time * 1.7f - 0.9f) * 0.1f; p.tailSide = sin(time * 1.1f) * 0.3f;
            break;
        }
        case Act.walk: {
            walk(ref p);
            break;
        }
        case Act.run: {
            run(ref p);
            break;
        }
        case Act.sit: {
            sit(ref p);
            break;
        }
        case Act.loading: {
            sit(ref p);
            p.headRoll = sin(time * 2.6f) * 0.2f; p.head.y = -sin(time * 2.6f) * 2.5f;
            break;
        }
        case Act.lieDown: {
            loaf(ref p);
            p.head = new V3(19, 0, 32 + sin(time * 1.8f) * 0.9f);
            p.headPitch = 0.26f; p.headRoll = sin(time * 1.1f) * 0.06f;
            p.fl = new V3(23, 6.5f, 5); p.fr = new V3(23, -6.5f, 5);
            p.tailSide = 0.9f + sin(time * 1.4f) * 0.22f; p.tailSideCurl = 0.35f;
            break;
        }
        case Act.sleep: {
            if (t < 0.45f) { sit(ref p); } else { loaf(ref p); }
            break;
        }
        case Act.wake: {
            if (t < 0.12f) { loaf(ref p); } else if (t < 0.65f) { bow(ref p); }
            break;
        }
        case Act.stretch: {
            if (t < 1.1f) { bow(ref p); p.tailUp += sin(time * 6) * 0.1f; }
            break;
        }
        case Act.drag: {
            walk(ref p);
            var hl = p.hl; var hr = p.hr;
            bow(ref p);
            p.hl = hl; p.hr = hr;
            p.hip = new V3(-13, 0, 35); p.chest = new V3(15, 0, 24); p.head = new V3(25, 0, 41);
            p.fl = new V3(32, 5, 7); p.fr = new V3(32, -5, 7);
            break;
        }
        case Act.roll: {
            p.hip = new V3(-6, 0, 21); p.chest = new V3(6, 0, 23); p.head = new V3(9, 0, 27); p.hipR = 18.5f; p.chestR = 18;
            p.fl = new V3(12, 5, 11); p.fr = new V3(12, -5, 11); p.hl = new V3(3, 7, 7); p.hr = new V3(3, -7, 7);
            p.headPitch = -0.7f; p.earBack = 0.8f; p.tuck = 1; p.tailBase = new V3(-13, 0, -4); p.tailUp = -1.2f; p.tailCurl = 0.62f; p.tailWave = 0;
            p.rollY = rollAngle;
            break;
        }
        case Act.scrollStretch: {
            var w = sin(time * 5.0f);
            p.hip = new V3(-25 - w * 5, 0, 30 + abs(w) * 3);
            p.chest = new V3(19 + w * 5, 0, 28 - abs(w) * 3);
            p.head = new V3(34 + w * 6, 0, 46 + w * 4);
            p.fl = new V3(30 + w * 8, 6, 5 + max(0, w) * 6);
            p.fr = new V3(30 - w * 6, -6, 5 + max(0, -w) * 6);
            p.hl = new V3(-28 - w * 6, 7, 5); p.hr = new V3(-28 + w * 4, -7, 5);
            p.squash = 0.14f * w; p.tailUp = 1.15f + w * 0.25f; p.tailCurl = 0.1f; p.headPitch = 0.15f + w * 0.18f;
            break;
        }
        case Act.dig: {
            var w = time * 13.0f; var l = max(0, sin(w)); var r = max(0, sin(w + PI));
            p.hip = new V3(-14, 0, 38 + sin(w * 2) * 1.2f);
            p.chest = new V3(14, 0, 23 - sin(w * 2) * 1.0f);
            p.head = new V3(29, sin(w * 0.5f) * 2.5f, 29 + sin(w * 2) * 1.5f);
            p.headPitch = -0.35f; p.earBack = 0.25f;
            p.fl = new V3(24 + sin(w) * 10, 6.5f, 5 + l * 10);
            p.fr = new V3(24 + sin(w + PI) * 10, -6.5f, 5 + r * 10);
            p.hl = new V3(-18, 8, 5); p.hr = new V3(-18, -8, 5);
            p.tailUp = 1.25f; p.tailSide = sin(w * 0.5f) * 0.45f;
            break;
        }
        case Act.shakeGently: {
            var s = sin(time * 18.0f);
            p.hip = new V3(-15, -s * 2.2f, 32);
            p.chest = new V3(11, s * 2.6f, 35);
            p.head = new V3(23, s * 4.5f, 58);
            p.headRoll = s * 0.34f; p.headYaw = s * 0.28f; p.earBack = 0.15f + abs(s) * 0.25f;
            p.tailUp = 1.15f; p.tailSide = -s * 0.7f; p.squash = abs(s) * 0.05f;
            break;
        }
        case Act.shakeHard: {
            if (t < 0.75f) {
                var s = sin(time * 32.0f);
                p.hip = new V3(-16, -s * 5.5f, 31 + abs(s) * 3);
                p.chest = new V3(12, s * 6.0f, 34);
                p.head = new V3(25, s * 8.0f, 54);
                p.headRoll = s * 0.55f; p.earBack = 0.75f; p.squash = -0.1f;
                p.fl = new V3(14 + s * 6, 8, 5 + max(0, s) * 8); p.fr = new V3(14 - s * 6, -8, 5 + max(0, -s) * 8);
            } else {
                var wob = sin(time * 7.0f);
                loaf(ref p);
                p.head = new V3(20, wob * 4.0f, 26 + cos(time * 7.0f) * 2.0f);
                p.headRoll = wob * 0.35f; p.headYaw = wob * 0.25f; p.earBack = 0.65f;
                p.squash = -0.12f;
            }
            break;
        }
        case Act.fall: {
            p.tailUp = 0.5f;
            if (t < 0.8f) {
                run(ref p); p.head.z += 4;
            } else if (t < 2.15f) {
                var k = sin(time * 9) * 1.5f;
                p.rollX = PI * 0.9f; p.lift = 2;
                p.hip = new V3(-16, 0, 33); p.chest = new V3(12, 0, 34); p.head = new V3(34, 0, 37); p.headPitch = -0.85f; p.headYaw = 0.35f * viewSide;
                p.fl = new V3(14 + k, 8, 1); p.fr = new V3(10 - k, -8, 1); p.hl = new V3(-20 - k, 8, 1); p.hr = new V3(-16 + k, -8, 1);
                p.tailUp = 0; p.tailCurl = 0.02f;
            } else { loaf(ref p); p.head.z += 8; }
            break;
        }
        }

        switch (act) {
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            var both = act == Act.bothPaws; float hit = 0.07f;
            if (t < hit) {
                var up = new V3(25, 0, 32);
                p.squash = 0.07f;
                if (both) { p.lift = 9; p.fl = up + new V3(4, 6, -6); p.fr = up + new V3(4, -6, -6); p.chest.z += 6; p.head += new V3(0, 0, 5); }
                else {
                    p.chest += new V3(0, 0, 4); p.head += new V3(-2, 0, 4);
                    if (act == Act.leftPaw) { p.fl = up + new V3(0, 7, 0); } else { p.fr = up + new V3(0, -7, 0); }
                }
            } else if (t < 0.3f) {
                p.chest = new V3(16, 0, 26); p.head = new V3(28, 0, 45); p.headPitch = 0.05f;
                if (both || act == Act.leftPaw) { p.fl = new V3(32, 4, 5); }
                if (both || act == Act.rightPaw) { p.fr = new V3(32, -4, 5); }
                p.tailUp = 1.5f; p.squash = both ? -0.12f : -0.07f;
            }
            break;
        }
        case Act.meow: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.8f) / 0.25f));
            p.squash = 0.07f * k; p.headPitch = 0.24f + 0.3f * k; p.head.z += 3 * k; p.mouth = k; p.earBack = 0.35f * k;
            break;
        }
        case Act.purr: {
            p.head.y = sin(time * 40) * 0.5f; p.hip.y = -sin(time * 40) * 0.5f; p.headPitch = 0.22f;
            var f = phase * 1;
            p.fl += foot(f, 4, 6); p.hr += foot(f, 4, 6); p.fr += foot(f + 0.5f, 4, 6); p.hl += foot(f + 0.5f, 4, 6);
            break;
        }
        }

        var look = wrapAngle(-PI / 2 - heading);
        switch (act) {
        case Act.sit: case Act.loading: case Act.sleep: case Act.lieDown: {
            p.headYaw = max(-0.5f, min(0.5f, look)); p.tailSide *= viewSide; p.tailSideCurl *= viewSide;
            break;
        }
        case Act.idle: {
            p.headYaw = max(-0.25f, min(0.25f, look));
            break;
        }
        }
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            var lean = push * 6; var bend = max(-1, min(1, turnRate * 0.09f));
            p.chest.x -= lean * 0.4f; p.head.x -= lean; p.head.z -= abs(lean) * 0.3f; p.hip.z -= max(0, -lean) * 0.6f; p.earBack += max(0, push) * 0.5f;
            p.tailUp -= push * 0.12f; p.tailSide -= bend * 0.8f; p.tailSideCurl -= bend * 0.05f;
            p.headYaw += bend * 0.35f; p.headRoll -= bend * 0.16f; p.head.y += bend * 3; p.hip.y -= bend * 2;
        }
        if (act is Act.idle or Act.sit or Act.lieDown or Act.walk or Act.loading) {
            if (time > blinkAt) { p.eyeOpen = 0; }
            if (time > twitchAt) { p.earBack += 0.3f; }
        }
        return p;
    }

    void walk(ref Pose p) {
        var w = phase * 2 * PI;
        // The stride length is how far the body travels in one cycle, so a
        // planted foot stays exactly where it was put down. A stride longer
        // than the body can take would read as a scurry, so the animal takes
        // more steps instead of longer ones.
        p.fl += foot(phase, 8, 22); p.hr += foot(phase + 0.08f, 7, 22);
        p.fr += foot(phase + 0.5f, 8, 22); p.hl += foot(phase + 0.58f, 7, 22);
        var bob = sin(w * 2) * 1.6f;
        p.hip.z += bob; p.chest.z -= bob * 0.6f; p.head.z -= bob * 0.5f; p.head.x += sin(w * 2 + 0.6f) * 0.9f;
        p.hip.y = sin(w) * 1.2f; p.chest.y = -sin(w) * 1;
        p.tailUp = 0.95f + sin(w * 2) * 0.07f; p.tailSide = sin(w) * 0.32f; p.tailCurl = 0.15f; p.tailWave = 0.14f; p.squash = sin(w * 2 + 0.5f) * 0.022f; p.headRoll = sin(w) * 0.045f;
    }
    void run(ref Pose p) {
        var w = phase * 2 * PI; var s = sin(w); var c = cos(w);
        p.hip = new V3(-18 - s * 4, 0, 29 + c * 4); p.chest = new V3(12 + s * 4, 0, 30 - c * 3); p.head = new V3(27 + s * 3, 0, 50 - c * 2.5f);
        // The body is lifted through the flight phase of the gallop, and the
        // height comes from the feet themselves, so the body is exactly on the
        // ground at every landing.
        var st = stanceOf(46);
        p.lift = flightLift(st, 7);
        // A running animal's feet also have to plant where the body arrives.
        // The stance slides back with the body; the swing lifts and reaches forward.
        var fl = foot(phase, 9, 46); var fr = foot(phase + 0.5f, 9, 46);
        var hl = foot(phase + 0.58f, 7, 44); var hr = foot(phase + 0.08f, 7, 44);
        p.fl = new V3(14 + fl.x, 6, 5 + fl.z);
        p.fr = new V3(14 + fr.x, -6, 5 + fr.z);
        p.hl = new V3(-17 + hl.x, 6.5f, 5 + hl.z);
        p.hr = new V3(-17 + hr.x, -6.5f, 5 + hr.z);
        p.squash = s * 0.05f; p.tailUp = 0.6f + c * 0.2f; p.tailCurl = 0.07f + s * 0.05f; p.tailWave = 0.16f; p.earBack = 0.35f; p.hipR = 13.5f; p.chestR = 12.5f;
    }
    void sit(ref Pose p) {
        var b = sin(time * 2.1f);
        p.hip = new V3(-8, 0, 17); p.chest = new V3(4, 0, 38 + b * 0.5f); p.head = new V3(9, 0, 63 + b * 0.8f); p.hipR = 18.5f + b * 0.2f; p.chestR = 14.5f;
        p.fl = new V3(12, 5, 5); p.fr = new V3(12, -5, 5); p.hl = new V3(5, 11, 5); p.hr = new V3(5, -11, 5);
        p.tailBase = new V3(-13, 0, -10); p.tailUp = -0.1f; p.tailCurl = 0.07f + max(0, sin(time * 1.3f)) * 0.09f;
        p.tailSide = 0.85f + sin(time * 0.9f) * 0.12f; p.tailSideCurl = 0.25f + sin(time * 0.9f - 0.8f) * 0.07f; p.tailWave = 0;
    }
    void loaf(ref Pose p) {
        var b = sin(time * 1.6f);
        p.hip = new V3(-12, 0, 15 + b * 0.5f); p.chest = new V3(6, 0, 14); p.head = new V3(17, 3, 20 + b * 0.5f); p.hipR = 16 + b * 0.5f; p.chestR = 14;
        p.fl = new V3(14, 7, 5); p.fr = new V3(14, -7, 5); p.hl = new V3(-6, 11, 5); p.hr = new V3(-6, -11, 5);
        p.headPitch = 0.1f; p.headRoll = 0.13f; p.tailBase = new V3(-13, 0, -9); p.tailUp = 0; p.tailCurl = 0; p.tailSide = 1; p.tailSideCurl = 0.42f; p.tailWave = 0;
    }
    void bow(ref Pose p) {
        p.hip = new V3(-14, 0, 37); p.chest = new V3(15, 0, 19); p.head = new V3(24, 0, 34); p.headPitch = 0.2f;
        p.fl = new V3(35, 6, 5); p.fr = new V3(35, -6, 5); p.tailUp = 1.2f; p.tailCurl = 0.1f;
    }

    /// The fish body plan: a long horizontal spindle that swims with a travelling wave.
    /// Each action maps onto a swimming motion rather than a mammalian one.
    Pose fishTarget() {
        var p = Pose.Rest;
        var longSwimmer = isShark || isDolphin;
        p.hip = new V3(longSwimmer ? -20 : -18, 0, isDolphin ? 27 : 25);
        p.chest = new V3(longSwimmer ? 12 : 10, 0, isDolphin ? 30 : 28);
        p.head = new V3(longSwimmer ? 29 : 26, 0, isDolphin ? 31 : (isShark ? 29 : 30));
        p.headPitch = 0.04f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.tailBase = new V3(-11, 0, 4);
        p.tailUp = 0.25f;
        p.tailCurl = 0.05f;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0.55f;
        p.hipR = 15.5f;
        p.chestR = 17.5f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        // How fast the body undulates, and how wide the tail sweeps.
        float rate = 4.2f;
        float amp = 1.0f;
        switch (act) {
        case Act.idle: case Act.sit: case Act.loading: case Act.lieDown: {
            rate = 2.0f; amp = 0.45f;
            break;
        }
        case Act.walk: {
            rate = 4.2f; amp = 0.9f;
            break;
        }
        case Act.run: {
            rate = 8.5f; amp = 1.35f;
            break;
        }
        case Act.sleep: {
            rate = 1.2f; amp = 0.25f;
            break;
        }
        case Act.roll: case Act.fall: case Act.shakeHard: {
            rate = 6.0f; amp = 1.1f;
            break;
        }
        case Act.stretch: case Act.wake: {
            rate = 3.0f; amp = 0.6f;
            break;
        }
        default: {
            rate = 4.2f; amp = 0.9f;
            break;
        }
        }
        // The wave travels from the head towards the tail.
        float t = time;
        float w = (float)(sin(t * rate)) * amp;
        float w1 = (float)(sin(t * rate - 0.9f));
        float w2 = (float)(sin(t * rate - 2.0f));
        float w3 = (float)(sin(t * rate - 2.6f));
        p.chest.y += w * 2.6f;
        p.head.y += w1 * 4.2f * amp;
        p.headRoll = w1 * 0.12f * amp;
        p.hip.y += w2 * 3.4f * amp;
        p.tailSide = w3 * 0.35f * amp;
        p.tailSideCurl = w3 * 0.28f * amp;

        switch (act) {
        case Act.sleep: {
            // Resting on the bottom: the body settles and the wave almost stops.
            p.hip = new V3(-18, 0, 18); p.chest = new V3(10, 0, 20); p.head = new V3(26, 0, 22);
            p.headPitch = 0.1f; p.hipR = 14.5f; p.chestR = 15.5f;
            break;
        }
        case Act.lieDown: {
            p.hip = new V3(-18, 0, 20); p.chest = new V3(10, 0, 23); p.head = new V3(26, 0, 25);
            p.hipR = 14.5f; p.chestR = 16;
            break;
        }
        case Act.sit: {
            // A fish "sitting" hovers upright, nose up.
            p.hip = new V3(-16, 0, 22); p.chest = new V3(8, 0, 30); p.head = new V3(20, 0, 42);
            p.headPitch = -0.25f; p.hipR = 13.5f; p.chestR = 15.5f;
            break;
        }
        case Act.run: {
            // A sprinting fish arches and drives forward; a dolphin porpoises gracefully.
            p.lift = isDolphin ? 4.5f + sin(t * 7.5f) * 4.0f : 3.5f;
            p.hip = new V3(-19, 0, 26); p.chest = new V3(11, 0, 29); p.head = new V3(28, 0, 31);
            if (isDolphin) { p.headPitch = -sin(t * 7.5f) * 0.2f; }
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            if (isShark) {
                var k = t < 0.09f ? t / 0.09f : max(0, 1 - (t - 0.09f) / 0.26f);
                p.mouth = k * 0.9f;
                p.head.x += k * 4;
                p.headPitch = 0.04f + k * 0.16f;
                p.fl.z = (act != Act.rightPaw ? 1 : 0) * k * 8;
                p.fr.z = (act != Act.leftPaw ? 1 : 0) * k * 8;
            }
            break;
        }
        case Act.meow: case Act.purr: {
            p.mouth = smooth(t / 0.12f) * (1 - smooth((t - 0.8f) / 0.25f));
            p.headPitch = 0.04f + p.mouth * 0.22f;
            p.head.z += p.mouth * 3;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-10, 0, 22); p.chest = new V3(8, 0, 24); p.head = new V3(20, 0, 26);
            p.hipR = 15.5f; p.chestR = 15.5f;
            break;
        }
        case Act.stretch: {
            // A fish "stretching" arches its back and fans the tail wide.
            p.chest.z += 6 * sin(min(1, t) * PI);
            p.head.z += 8 * sin(min(1, t) * PI);
            p.headPitch = -0.2f * sin(min(1, t) * PI);
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.16f;
            break;
        }
        case Act.wake: {
            p.head.z += 6 * smooth(t / 0.6f);
            p.headPitch = 0.04f + 0.2f * smooth(t / 0.6f);
            break;
        }
        }

        // Look toward the pointer, like the other animals do.
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.22f, min(0.22f, look));
        }
        return p;
    }

    /// The seal body plan: a plump teardrop body with front flippers and tucked hind tail flippers
    /// that galumphs forward with a bouncy inchworm rhythm.
    Pose sealTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-16, 0, 17);
        p.chest = new V3(10, 0, 24);
        p.head = new V3(23, 0, 39);
        p.headPitch = 0.08f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(10, 14, 4); p.fr = new V3(10, -14, 4);
        p.hl = new V3(-18, 5, 4); p.hr = new V3(-18, -5, 4);
        p.tailBase = new V3(-11, 0, 2);
        p.tailUp = 0.12f;
        p.tailCurl = 0.04f;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0.25f;
        p.hipR = 15.5f;
        p.chestR = 18.5f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.2f);
        switch (act) {
        case Act.walk: case Act.drag: {
            var bounce = max(0, sin(w));
            var row = sin(w);
            p.chest.z += bounce * 5.0f;
            p.head.z += bounce * 6.0f;
            p.head.x += row * 3.0f;
            p.hip.x += sin(w - 1.1f) * 3.5f;
            p.hip.z += max(0, sin(w - 1.2f)) * 2.5f;
            p.squash = sin(w) * 0.07f;
            p.fl = new V3(10 + row * 7, 15, 4 + bounce * 6);
            p.fr = new V3(10 + row * 7, -15, 4 + bounce * 6);
            p.tailSide = sin(w) * 0.22f;
            break;
        }
        case Act.run: {
            var bounce = abs(sin(w));
            var row = sin(w);
            // The flippers push the body along, so they give back the travel.
            var back = groundDrift() * frac(phase);
            p.lift = bounce * 4.0f;
            p.chest.z += bounce * 6.5f;
            p.head.z += bounce * 7.5f;
            p.head.x += row * 4.5f;
            p.squash = sin(w * 2) * 0.09f;
            p.fl = new V3(11 + row * 9 - back, 16, 5 + bounce * 8);
            p.fr = new V3(11 + row * 9 - back, -16, 5 + bounce * 8);
            p.tailSide = sin(w) * 0.32f;
            break;
        }
        case Act.sit: {
            p.hip = new V3(-14, 0, 16); p.chest = new V3(9, 0, 31); p.head = new V3(18, 0, 50);
            p.headPitch = -0.18f;
            p.fl = new V3(12, 13, 5); p.fr = new V3(12, -13, 5);
            break;
        }
        case Act.lieDown: case Act.sleep: {
            p.hip = new V3(-17, 0, 14); p.chest = new V3(9, 0, 18); p.head = new V3(23, 0, 26 + breathe * 0.8f);
            p.headPitch = 0.22f;
            p.hipR = 16; p.chestR = 18;
            p.fl = new V3(8, 13, 2); p.fr = new V3(8, -13, 2);
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            var k = t < 0.08f ? t / 0.08f : max(0, 1 - (t - 0.08f) / 0.32f);
            p.chest.z += k * 4; p.head.z += k * 5; p.headPitch = -0.15f * k;
            if (act != Act.rightPaw) { p.fl = new V3(16, 12 - k * 4, 4 + k * 14); }
            if (act != Act.leftPaw) { p.fr = new V3(16, -12 + k * 4, 4 + k * 14); }
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.75f) / 0.25f));
            p.mouth = k;
            p.head.z += 5 * k; p.headPitch = -0.25f * k;
            p.fl.z += 4 * k; p.fr.z += 4 * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-10, 0, 20); p.chest = new V3(8, 0, 22); p.head = new V3(18, 0, 28);
            break;
        }
        case Act.stretch: case Act.wake: {
            var k = sin(min(1, t) * PI);
            p.chest.z += 7 * k; p.head.z += 12 * k; p.headPitch = -0.28f * k;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.22f;
            break;
        }
        default: {
            p.head.z += breathe * 0.9f; p.chest.z += breathe * 0.5f;
            p.tailSide = sin(time * 1.4f) * 0.15f;
            break;
        }
        }

        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.sit || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.24f, min(0.24f, look));
        }
        return p;
    }

    /// The sea turtle body plan: a low gliding domed shell with rowing front paddle flippers.
    Pose turtleTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-14, 0, 20);
        p.chest = new V3(10, 0, 22);
        p.head = new V3(35, 0, 27);
        p.headPitch = 0.06f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(12, 16, 4); p.fr = new V3(12, -16, 4);
        p.hl = new V3(-14, 11, 4); p.hr = new V3(-14, -11, 4);
        p.tailBase = new V3(-12, 0, 0);
        p.hipR = 16.0f;
        p.chestR = 16.5f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.0f);
        switch (act) {
        case Act.walk: case Act.drag: {
            var row = sin(w);
            var lift = max(0, sin(w));
            p.chest.z += lift * 2.2f;
            p.head.z += lift * 2.6f;
            p.fl = new V3(12 + row * 11, 16, 4 + lift * 6);
            p.fr = new V3(12 + row * 11, -16, 4 + lift * 6);
            p.hl = new V3(-14 - row * 5, 11, 4);
            p.hr = new V3(-14 - row * 5, -11, 4);
            break;
        }
        case Act.run: {
            var row = sin(w);
            var lift = abs(sin(w));
            p.lift = 2.5f + lift * 2.5f;
            p.fl = new V3(13 + row * 14, 17, 5 + lift * 8);
            p.fr = new V3(13 + row * 14, -17, 5 + lift * 8);
            break;
        }
        case Act.sit: {
            p.hip = new V3(-14, 0, 18); p.chest = new V3(10, 0, 22); p.head = new V3(29, 0, 32);
            p.headPitch = -0.18f;
            break;
        }
        case Act.sleep: case Act.lieDown: {
            // Tuck head slightly toward the shell while resting
            p.hip = new V3(-14, 0, 16); p.chest = new V3(10, 0, 17); p.head = new V3(21, 0, 20 + breathe * 0.5f);
            p.headPitch = 0.16f;
            p.fl = new V3(6, 14, 2); p.fr = new V3(6, -14, 2);
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            var k = t < 0.09f ? t / 0.09f : max(0, 1 - (t - 0.09f) / 0.3f);
            if (act != Act.rightPaw) { p.fl = new V3(18, 16, 4 + k * 12); }
            if (act != Act.leftPaw) { p.fr = new V3(18, -16, 4 + k * 12); }
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.75f) / 0.25f));
            p.mouth = k; p.head.x += 4 * k; p.head.z += 3 * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            break;
        }
        default: {
            p.head.z += breathe * 0.8f;
            break;
        }
        }
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.sit || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.22f, min(0.22f, look));
        }
        return p;
    }

    /// The crab body plan: a broad, flat carapace held sideways, with eight fanning legs.
    /// It scuttles sideways rather than forwards, so the whole body yaws with the gait.
    Pose crabTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-6, 0, 26);
        p.chest = new V3(8, 0, 29);
        p.head = new V3(20, 0, 32);
        p.headPitch = 0.02f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(12, 22, 3); p.fr = new V3(12, -22, 3);
        p.hl = new V3(-8, 22, 3); p.hr = new V3(-8, -22, 3);
        p.tailBase = new V3(-11, 0, 0);
        p.tailUp = 0;
        p.tailCurl = 0;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0;
        p.hipR = 16.0f;
        p.chestR = 16.5f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.4f);
        switch (act) {
        case Act.walk: case Act.drag: {
            // The legs scuttle in a sideways ripple, and the body rocks a little.
            var ripple = sin(w * 2);
            p.chest.z += abs(ripple) * 2.0f;
            p.head.z += abs(ripple) * 2.4f;
            p.chest.y += ripple * 2.6f;
            p.head.y += ripple * 4.0f;
            p.hip.y += ripple * 2.2f;
            p.squash = ripple * 0.05f;
            // The legs push sideways, so they step sideways.
            var fl0 = legStep(phase, groundDrift(), stanceShare, 4);
            var fr0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
            var hl0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
            var hr0 = legStep(phase, groundDrift(), stanceShare, 4);
            p.fl = new V3(p.fl.x, p.fl.y - fl0.x, p.fl.z + fl0.z);
            p.fr = new V3(p.fr.x, p.fr.y - fr0.x, p.fr.z + fr0.z);
            p.hl = new V3(p.hl.x, p.hl.y - hl0.x, p.hl.z + hl0.z);
            p.hr = new V3(p.hr.x, p.hr.y - hr0.x, p.hr.z + hr0.z);
            break;
        }
        case Act.run: {
            var ripple = sin(w * 3);
            p.lift = abs(ripple) * 2.5f;
            p.chest.z += abs(ripple) * 3.0f;
            p.head.z += abs(ripple) * 3.4f;
            p.chest.y += ripple * 4.0f;
            p.head.y += ripple * 6.0f;
            p.squash = ripple * 0.07f;
            // The legs push sideways, so they give back the sideways travel.
            var back = groundDrift() * frac(phase);
            p.fl = new V3(p.fl.x, p.fl.y - back, p.fl.z); p.fr = new V3(p.fr.x, p.fr.y - back, p.fr.z);
            p.hl = new V3(p.hl.x, p.hl.y - back, p.hl.z); p.hr = new V3(p.hr.x, p.hr.y - back, p.hr.z);
            break;
        }
        case Act.sit: {
            p.hip = new V3(-6, 0, 18); p.chest = new V3(8, 0, 30); p.head = new V3(20, 0, 34);
            p.headPitch = -0.14f;
            break;
        }
        case Act.sleep: case Act.lieDown: {
            p.hip = new V3(-7, 0, 13); p.chest = new V3(7, 0, 15); p.head = new V3(19, 0, 16 + breathe * 0.5f);
            p.headPitch = 0.14f;
            p.hipR = 15; p.chestR = 15;
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            // A crab snaps its claws shut.
            var k = t < 0.08f ? t / 0.08f : max(0, 1 - (t - 0.08f) / 0.32f);
            p.head.x += k * 4;
            p.head.z += k * 3;
            p.headPitch = -0.1f * k;
            p.squash = -0.06f * k;
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.75f) / 0.25f));
            p.mouth = k;
            p.head.z += 3 * k;
            p.headPitch = -0.12f * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-6, 0, 20); p.chest = new V3(6, 0, 22); p.head = new V3(16, 0, 24);
            break;
        }
        case Act.stretch: case Act.wake: {
            var k = sin(min(1, t) * PI);
            p.chest.z += 4 * k; p.head.z += 8 * k; p.headPitch = -0.2f * k;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.16f;
            break;
        }
        default: {
            p.head.z += breathe * 0.7f;
            p.chest.z += breathe * 0.4f;
            break;
        }
        }
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.2f, min(0.2f, look));
        }
        return p;
    }

    /// The frog body plan: a squat, wide body with huge folded hind legs.
    /// It moves by hopping, so the walk cycle is a series of crouch-and-leap arcs.
    Pose frogTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-16, 0, 20);
        p.chest = new V3(8, 0, 24);
        p.head = new V3(26, 0, 32);
        p.headPitch = 0.06f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(12, 9, 3); p.fr = new V3(12, -9, 3);
        p.hl = new V3(-12, 11, 3); p.hr = new V3(-12, -11, 3);
        p.tailBase = new V3(-11, 0, 2);
        p.tailUp = 0;
        p.tailCurl = 0;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0;
        p.hipR = 15.5f;
        p.chestR = 16.0f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.6f);
        switch (act) {
        case Act.walk: case Act.drag: {
            // A frog hops: crouch, launch, glide, land.
            var hop = max(0, sin(w));
            p.lift = hop * 7.0f;
            p.hip.z += hop * 3.0f;
            p.chest.z += hop * 4.0f;
            p.head.z += hop * 5.0f;
            p.squash = -hop * 0.10f;
            // The feet are on the ground only at the end of the cycle, while
            // the body pushes off and flies over them, and while they are
            // down they stay over the ground.
            var hl0 = foot(phase + 0.5f, 5, 22); var hr0 = foot(phase + 0.5f, 5, 22);
            var fl0 = foot(phase + 0.5f, 5, 22); var fr0 = foot(phase + 0.5f, 5, 22);
            p.hl = new V3(p.hl.x + hl0.x, 11, p.hl.z + hl0.z);
            p.hr = new V3(p.hr.x + hr0.x, -11, p.hr.z + hr0.z);
            p.fl = new V3(p.fl.x + fl0.x, 9, p.fl.z + fl0.z);
            p.fr = new V3(p.fr.x + fr0.x, -9, p.fr.z + fr0.z);
            break;
        }
        case Act.run: {
            // Faster, higher hops.
            var hop = max(0, sin(w));
            p.lift = hop * 11.0f;
            p.hip.z += hop * 4.5f;
            p.chest.z += hop * 6.0f;
            p.head.z += hop * 7.0f;
            p.squash = -hop * 0.14f;
            // The feet are on the ground only at the end of the cycle, while
            // the body pushes off and flies over them, and while they are
            // down they stay over the ground.
            var hl0 = foot(phase + 0.5f, 8, 26); var hr0 = foot(phase + 0.5f, 8, 26);
            var fl0 = foot(phase + 0.5f, 5, 26); var fr0 = foot(phase + 0.5f, 5, 26);
            p.hl = new V3(-12 + hop * 8 + hl0.x, 11, 3 + hl0.z);
            p.hr = new V3(-12 + hop * 8 + hr0.x, -11, 3 + hr0.z);
            p.fl = new V3(12 + fl0.x, 9, 3 + fl0.z);
            p.fr = new V3(12 + fr0.x, -9, 3 + fr0.z);
            break;
        }
        case Act.sit: {
            p.hip = new V3(-16, 0, 17); p.chest = new V3(7, 0, 26); p.head = new V3(22, 0, 36);
            p.headPitch = -0.16f;
            break;
        }
        case Act.sleep: case Act.lieDown: {
            // A frog rests flat on the ground, legs tucked.
            p.hip = new V3(-16, 0, 13); p.chest = new V3(7, 0, 15); p.head = new V3(22, 0, 17 + breathe * 0.4f);
            p.headPitch = 0.12f;
            p.hipR = 14; p.chestR = 14.5f;
            p.hl = new V3(-8, 12, 2); p.hr = new V3(-8, -12, 2);
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            // A frog's long tongue lashes out at whatever was clicked.
            var k = t < 0.09f ? t / 0.09f : max(0, 1 - (t - 0.09f) / 0.3f);
            if (act != Act.rightPaw) { p.fl = new V3(12 + k * 12, 9, 3 + k * 8); }
            if (act != Act.leftPaw) { p.fr = new V3(12 + k * 12, -9, 3 + k * 8); }
            p.head.x += k * 3;
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.75f) / 0.25f));
            p.mouth = k;
            p.head.z += 4 * k;
            p.headPitch = -0.16f * k;
            p.chest.z += 2 * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-14, 0, 18); p.chest = new V3(6, 0, 20); p.head = new V3(20, 0, 23);
            break;
        }
        case Act.stretch: case Act.wake: {
            var k = sin(min(1, t) * PI);
            p.chest.z += 5 * k; p.head.z += 8 * k; p.headPitch = -0.24f * k;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.16f;
            break;
        }
        default: {
            // Breathing: the whole body swells gently.
            p.chest.z += breathe * 0.9f;
            p.hip.z += breathe * 0.5f;
            p.squash = breathe * 0.03f;
            break;
        }
        }
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.2f, min(0.2f, look));
        }
        return p;
    }

    /// The squirrel body plan: an upright torso perched on the haunches, with the
    /// front paws held at the chest and a huge bushy tail arched over the back.
    Pose squirrelTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-9, 0, 24);
        p.chest = new V3(5, 0, 48);
        p.head = new V3(11, 0, 66);
        p.headPitch = 0.06f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(9, 6, 36); p.fr = new V3(9, -6, 36);
        p.hl = new V3(-7, 8, 4); p.hr = new V3(-7, -8, 4);
        p.tailBase = new V3(-13, 0, 24);
        // The tail sweeps up and forward over the back, ending in a plume above the head.
        p.tailUp = 1.38f;
        p.tailCurl = 0.24f;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0.22f;
        p.hipR = 16.5f;
        p.chestR = 15.0f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.4f);
        switch (act) {
        case Act.walk: case Act.drag: {
            // Squirrels scamper with a quick vertical bob.
            var bob = abs(sin(w * 2));
            p.chest.z += bob * 2.6f;
            p.head.z += bob * 3.0f;
            p.hip.z += bob * 1.4f;
            p.head.x += sin(w * 2 + 0.5f) * 1.2f;
            p.squash = sin(w * 2) * 0.03f;
            // The hind feet carry the animal, so they step: they are planted
            // while the body moves over them, and they lift and reach forward
            // in the rest of the cycle. The front paws stay tucked at the chest.
            var hl0 = legStep(phase, groundDrift(), stanceShare, 5);
            var hr0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 5);
            p.hl = new V3(p.hl.x + hl0.x, p.hl.y, p.hl.z + hl0.z);
            p.hr = new V3(p.hr.x + hr0.x, p.hr.y, p.hr.z + hr0.z);
            break;
        }
        case Act.run: {
            var bob = abs(sin(w * 2));
            p.lift = bob * 3.0f;
            p.chest.z += bob * 3.4f;
            p.head.z += bob * 4.0f;
            // The hind feet carry the animal, so they step: they are planted
            // while the body moves over them, and they lift and reach forward
            // in the rest of the cycle.
            var hl0 = legStep(phase, groundDrift(), stanceShare, 6);
            var hr0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 6);
            p.hl = new V3(p.hl.x + hl0.x, p.hl.y, p.hl.z + hl0.z);
            p.hr = new V3(p.hr.x + hr0.x, p.hr.y, p.hr.z + hr0.z);
            p.squash = sin(w * 2) * 0.04f;
            break;
        }
        case Act.sit: {
            p.hip = new V3(-9, 0, 22); p.chest = new V3(5, 0, 44); p.head = new V3(11, 0, 60);
            break;
        }
        case Act.sleep: case Act.lieDown: {
            // A squirrel curls up, tail wrapped over its nose.
            p.hip = new V3(-8, 0, 14); p.chest = new V3(4, 0, 20); p.head = new V3(10, 0, 26 + breathe * 0.5f);
            p.headPitch = 0.16f;
            p.hipR = 15; p.chestR = 14;
            p.tailUp = 1.5f;
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            // A squirrel nibbles: the front paws come up to the mouth.
            var k = t < 0.08f ? t / 0.08f : max(0, 1 - (t - 0.08f) / 0.32f);
            p.fl = new V3(14, 5, 48 + k * 6); p.fr = new V3(14, -5, 48 + k * 6);
            p.head.z += k * 2;
            p.headPitch = -0.12f * k;
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.75f) / 0.25f));
            p.mouth = k;
            p.head.z += 4 * k;
            p.headPitch = -0.16f * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-8, 0, 20); p.chest = new V3(4, 0, 22); p.head = new V3(10, 0, 26);
            break;
        }
        case Act.stretch: case Act.wake: {
            var k = sin(min(1, t) * PI);
            p.chest.z += 5 * k; p.head.z += 9 * k; p.headPitch = -0.2f * k;
            p.tailUp += 0.3f * k;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.16f;
            break;
        }
        default: {
            p.chest.z += breathe * 0.8f;
            p.head.z += breathe * 0.5f;
            p.tailSide = sin(time * 1.3f) * 0.2f;
            break;
        }
        }
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.24f, min(0.24f, look));
        }
        return p;
    }

    /// The giraffe body plan: a tall body on very long legs, with a very long neck.
    /// The head rides high above everything else, which is the whole point of a giraffe.
    Pose giraffeTarget() {
        var p = Pose.Rest;
        p.hip = new V3(-14, 0, 52);
        p.chest = new V3(10, 0, 58);
        p.head = new V3(24, 0, 122);
        p.headPitch = 0.12f;
        p.headRoll = 0;
        p.headYaw = 0;
        p.earBack = 0;
        p.fl = new V3(12, 7, 5); p.fr = new V3(12, -7, 5);
        p.hl = new V3(-16, 7.5f, 5); p.hr = new V3(-16, -7.5f, 5);
        p.tailBase = new V3(-13, 0, 14);
        p.tailUp = 0.55f;
        p.tailCurl = 0.10f;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0.30f;
        p.hipR = 13.5f;
        p.chestR = 13.0f;
        p.squash = 0;
        p.lift = 0;
        p.eyeOpen = 1;

        float w = phase * 2 * PI;
        var breathe = sin(time * 2.0f);
        switch (act) {
        case Act.walk: case Act.drag: {
            // A giraffe's long legs stride in a slow, wide, rolling walk.
            var bob = sin(w * 2) * 1.4f;
            p.fl += foot(phase, 6, 18); p.hr += foot(phase + 0.08f, 5, 18);
            p.fr += foot(phase + 0.5f, 6, 18); p.hl += foot(phase + 0.58f, 5, 18);
            p.hip.z += bob; p.chest.z -= bob * 0.6f; p.head.z -= bob * 0.4f;
            p.squash = sin(w * 2 + 0.5f) * 0.02f;
            break;
        }
        case Act.run: {
            var s = sin(w); var c = cos(w);
            p.hip.z += c * 3.0f; p.chest.z -= c * 2.0f; p.head.z -= c * 1.5f;
            // The body is lifted through the flight phase, so it is on the
            // ground at every landing.
            p.lift = flightLift(stanceOf(40), 4.0f);
            var fl = foot(phase, 8, 40); var fr = foot(phase + 0.5f, 8, 40);
            var hl = foot(phase + 0.58f, 6, 38); var hr = foot(phase + 0.08f, 6, 38);
            p.fl = new V3(13 + fl.x, 7, 5 + fl.z); p.fr = new V3(13 + fr.x, -7, 5 + fr.z);
            p.hl = new V3(-15 + hl.x, 7.5f, 5 + hl.z); p.hr = new V3(-15 + hr.x, -7.5f, 5 + hr.z);
            p.squash = s * 0.03f;
            break;
        }
        case Act.sit: {
            // A giraffe folds its long legs under its body.
            p.hip = new V3(-13, 0, 30); p.chest = new V3(9, 0, 44); p.head = new V3(24, 0, 92);
            p.headPitch = 0.04f;
            p.fl = new V3(10, 6, 5); p.fr = new V3(10, -6, 5);
            p.hl = new V3(0, 10, 5); p.hr = new V3(0, -10, 5);
            break;
        }
        case Act.sleep: case Act.lieDown: {
            // A giraffe folds its neck down to the ground to sleep.
            p.hip = new V3(-14, 0, 22); p.chest = new V3(10, 0, 26); p.head = new V3(30, 0, 32 + breathe * 0.6f);
            p.headPitch = 0.30f;
            p.hipR = 13; p.chestR = 13.5f;
            break;
        }
        case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            var k = t < 0.09f ? t / 0.09f : max(0, 1 - (t - 0.09f) / 0.3f);
            if (act != Act.rightPaw) { p.fl = new V3(18 + k * 4, 6, 5 + k * 10); }
            if (act != Act.leftPaw) { p.fr = new V3(18 + k * 4, -6, 5 + k * 10); }
            p.head.x += k * 3;
            break;
        }
        case Act.meow: case Act.purr: {
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.8f) / 0.25f));
            p.mouth = k;
            p.head.x += 3 * k;
            p.head.z += 4 * k;
            p.headPitch = 0.10f - 0.2f * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-10, 0, 24); p.chest = new V3(8, 0, 26); p.head = new V3(20, 0, 30);
            break;
        }
        case Act.stretch: case Act.wake: {
            var k = sin(min(1, t) * PI);
            p.chest.z += 4 * k; p.head.z += 10 * k;
            p.headPitch = 0.10f - 0.16f * k;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.14f;
            break;
        }
        default: {
            p.chest.z += breathe * 0.6f;
            p.head.z += breathe * 0.3f;
            break;
        }
        }
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.22f, min(0.22f, look));
        }
        return p;
    }

    /// The catalogue body plan: one parameterised pose driven by the species' gait.
    ///
    /// Every catalogue species shares this skeleton. The gait decides how the
    /// body moves, and the profile's proportions decide how it is built.
    Pose catalogTarget(SpeciesProfile catalogProfile) {
        var p = Pose.Rest;
        float w = phase * 2 * PI;
        var breathe = sin(time * 2.3f);
        // The profile's proportions scale the body: how long it is, how thick it is,
        // how high the neck rides and how long the legs are.
        var bodyLen = catalogProfile.bodyLen; var girth = catalogProfile.girth;
        var legLen = catalogProfile.legLen; var neckLen = catalogProfile.neck;

        // A horizontal swimmer lies flat; a serpent lies even flatter; the rest stand.
        switch (catalogProfile.aspect) {
        case Aspect.fish: case Aspect.cetacean: {
            p.hip = new V3(-18 * bodyLen, 0, 26); p.chest = new V3(10 * bodyLen, 0, 29); p.head = new V3(26 * bodyLen, 0, 30);
            p.headPitch = 0.04f;
            p.hipR = 15.5f * girth; p.chestR = 17.5f * girth;
            p.tailUp = 0.25f; p.tailCurl = 0.05f; p.tailWave = 0.55f;
            p.fl = new V3(12, 8, 4); p.fr = new V3(12, -8, 4);
            p.hl = new V3(-14, 8, 4); p.hr = new V3(-14, -8, 4);
            break;
        }
        case Aspect.serpent: {
            p.hip = new V3(-18 * bodyLen, 0, 14); p.chest = new V3(10 * bodyLen, 0, 15); p.head = new V3(24 * bodyLen, 0, 17);
            p.headPitch = 0.06f;
            p.hipR = 12.5f * girth; p.chestR = 13.0f * girth;
            p.tailUp = 0.12f; p.tailCurl = 0.06f; p.tailWave = 0.7f;
            p.fl = new V3(10, 9, 3); p.fr = new V3(10, -9, 3);
            p.hl = new V3(-14, 9, 3); p.hr = new V3(-14, -9, 3);
            break;
        }
        case Aspect.jelly: {
            p.hip = new V3(-6, 0, 16); p.chest = new V3(4, 0, 30); p.head = new V3(4, 0, 32);
            p.headPitch = 0.0f;
            p.hipR = 9 * girth; p.chestR = 10 * girth;
            p.tailUp = 0; p.tailCurl = 0;
            p.fl = new V3(4, 6, 12); p.fr = new V3(4, -6, 12);
            p.hl = new V3(-4, 6, 10); p.hr = new V3(-4, -6, 10);
            break;
        }
        case Aspect.arachnid: case Aspect.insect: {
            p.hip = new V3(-10 * bodyLen, 0, 17); p.chest = new V3(8 * bodyLen, 0, 18); p.head = new V3(19 * bodyLen, 0, 19);
            p.headPitch = 0.04f;
            p.hipR = 11.0f * girth; p.chestR = 11.5f * girth;
            p.tailUp = 0.1f; p.tailCurl = 0.05f;
            p.fl = new V3(8, 9, 3); p.fr = new V3(8, -9, 3);
            p.hl = new V3(-9, 9, 3); p.hr = new V3(-9, -9, 3);
            break;
        }
        default: {
            // A four-legged animal stands on four legs. Longer legs raise the body,
            // which is what makes an ostrich tall and a mouse low.
            var stand = (legLen - 1) * 22;
            p.hip = new V3(-17 * bodyLen, 0, 30 + stand); p.chest = new V3(11 * bodyLen, 0, 31 + stand);
            p.head = new V3(23 * bodyLen, 0, 54 + stand + (neckLen - 1) * 20);
            p.headPitch = 0.24f;
            p.hipR = 14.5f * girth; p.chestR = 13.5f * girth;
            p.fl = new V3(13, 7, 5); p.fr = new V3(13, -7, 5);
            p.hl = new V3(-20, 7.5f, 5); p.hr = new V3(-20, -7.5f, 5);
            p.tailUp = 0.98f; p.tailCurl = 0.135f; p.tailWave = 0.1f;
            break;
        }
        }
        var moving = act == Act.walk || act == Act.run || act == Act.drag;
        if (moving || catalogProfile.gait == Gait.swim || catalogProfile.gait == Gait.pulse) {
            switch (catalogProfile.gait) {
            case Gait.walk: {
                p.fl += foot(phase, 8, 22); p.hr += foot(phase + 0.08f, 7, 22);
                p.fr += foot(phase + 0.5f, 8, 22); p.hl += foot(phase + 0.58f, 7, 22);
                var bob = sin(w * 2) * 1.6f;
                p.hip.z += bob; p.chest.z -= bob * 0.6f; p.head.z -= bob * 0.5f;
                p.head.x += sin(w * 2 + 0.6f) * 0.9f;
                p.hip.y = sin(w) * 1.2f; p.chest.y = -sin(w);
                p.tailUp = 0.95f + sin(w * 2) * 0.07f; p.tailSide = sin(w) * 0.32f;
                p.tailCurl = 0.15f; p.tailWave = 0.14f; p.squash = sin(w * 2 + 0.5f) * 0.022f;
                break;
            }
            case Gait.scamper: {
                // Small, fast, jittery: many tiny steps and a quick body tremble.
                // The feet cycle faster than the body, so each one has to give
                // back the distance the body covers in one of its own cycles. The
                // leg has to be long enough for that, or the foot only touches
                // the ground for a moment and skates.
                float sc = 2.6f;
                var reach = max(14, (speed > 0 ? speed / max(0.2f, gait) : 0) / sc * stanceShare);
                // The feet cycle several times in one body cycle, so they are
                // measured from the continuous cycle count rather than from the
                // phase, which wraps at the end of every body cycle.
                var c = cycles * sc;
                p.fl += foot(c, 4, reach, sc); p.hr += foot(c + 0.08f, 4, reach, sc);
                p.fr += foot(c + 0.5f, 4, reach, sc); p.hl += foot(c + 0.58f, 4, reach, sc);
                p.hip.z += sin(w * 6) * 0.7f; p.chest.z += sin(w * 6 + 1) * 0.7f;
                p.head.z += sin(w * 6 + 0.5f) * 0.9f;
                p.tailSide = sin(w * 3) * 0.4f;
                p.squash = sin(w * 6) * 0.02f;
                break;
            }
            case Gait.waddle: {
                // A rolling side-to-side sway, the way a duck or a hippo moves.
                var roll = sin(w);
                p.hip.y += roll * 3.2f; p.chest.y -= roll * 3.2f; p.head.y += roll * 4.5f;
                p.hip.z += abs(roll) * 1.6f; p.chest.z += abs(roll) * 1.2f;
                p.headRoll = roll * 0.10f;
                // The waddle rolls the body from side to side, and the feet
                // shuffle sideways with it. The feet also have to give back the
                // forward travel, or they skate along the ground behind the
                // animal.
                var rollBack = groundDrift() * frac(phase);
                var fl0 = foot(phase, 3, 20); var fr0 = foot(phase + 0.5f, 3, 20);
                var hl0 = foot(phase + 0.5f, 3, 20); var hr0 = foot(phase, 3, 20);
                p.fl = new V3(p.fl.x + fl0.x, p.fl.y - rollBack, p.fl.z + fl0.z);
                p.fr = new V3(p.fr.x + fr0.x, p.fr.y - rollBack, p.fr.z + fr0.z);
                p.hl = new V3(p.hl.x + hl0.x, p.hl.y - rollBack, p.hl.z + hl0.z);
                p.hr = new V3(p.hr.x + hr0.x, p.hr.y - rollBack, p.hr.z + hr0.z);
                p.tailSide = roll * 0.3f;
                p.squash = roll * 0.03f;
                break;
            }
            case Gait.slither: {
                // An S-wave runs from the head down the body.
                var a = sin(w * 2) * 5.5f;
                p.chest.y += a; p.head.y += a * 1.6f; p.hip.y += a * 0.8f;
                p.headRoll = sin(w * 2 - 0.8f) * 0.10f;
                p.head.x += sin(w * 2) * 1.5f;
                p.tailSide = sin(w * 2 - 1.4f) * 0.5f;
                p.tailSideCurl = sin(w * 2 - 1.4f) * 0.35f;
                p.squash = sin(w * 4) * 0.02f;
                // The legs are short and stay on the ground, so they step: they
                // are planted while the body moves over them, and they lift and
                // reach forward in the rest of the cycle.
                var fl0 = legStep(phase, groundDrift(), stanceShare, 4);
                var fr0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
                var hl0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
                var hr0 = legStep(phase, groundDrift(), stanceShare, 4);
                p.fl = new V3(p.fl.x + fl0.x, p.fl.y, p.fl.z + fl0.z);
                p.fr = new V3(p.fr.x + fr0.x, p.fr.y, p.fr.z + fr0.z);
                p.hl = new V3(p.hl.x + hl0.x, p.hl.y, p.hl.z + hl0.z);
                p.hr = new V3(p.hr.x + hr0.x, p.hr.y, p.hr.z + hr0.z);
                break;
            }
            case Gait.scuttle: {
                // Many legs move in a travelling ripple, and the body rocks with them.
                var ripple = sin(w * 2);
                p.hip.y += ripple * 2.4f; p.chest.y += ripple * 1.6f; p.head.y += ripple * 3.6f;
                p.chest.z += abs(ripple) * 1.6f; p.head.z += abs(ripple) * 2.0f;
                p.headRoll = ripple * 0.08f;
                p.tailSide = ripple * 0.35f;
                p.squash = ripple * 0.025f;
                // The same rule for the many-legged animals: their legs step.
                var fl0 = legStep(phase, groundDrift(), stanceShare, 4);
                var fr0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
                var hl0 = legStep(phase + 0.5f, groundDrift(), stanceShare, 4);
                var hr0 = legStep(phase, groundDrift(), stanceShare, 4);
                p.fl = new V3(p.fl.x + fl0.x, p.fl.y, p.fl.z + fl0.z);
                p.fr = new V3(p.fr.x + fr0.x, p.fr.y, p.fr.z + fr0.z);
                p.hl = new V3(p.hl.x + hl0.x, p.hl.y, p.hl.z + hl0.z);
                p.hr = new V3(p.hr.x + hr0.x, p.hr.y, p.hr.z + hr0.z);
                break;
            }
            case Gait.flutter: {
                // Wings beat fast; the body lifts and drops with them.
                var beat = sin(w * 4);
                p.lift = max(0, beat) * 4.0f;
                p.chest.z += abs(beat) * 1.4f; p.head.z += abs(beat) * 2.0f;
                p.fl.z += max(0, beat) * 9; p.fr.z += max(0, -beat) * 9;
                p.tailSide = sin(w * 2) * 0.25f;
                p.squash = beat * 0.03f;
                break;
            }
            case Gait.pulse: {
                // A bell contracts and relaxes.
                var pulse = sin(w * 2);
                p.chest.z += pulse * 3.5f; p.hip.z += pulse * 2.0f;
                p.squash = pulse * 0.14f;
                p.head.z += pulse * 1.5f;
                break;
            }
            case Gait.swim: {
                // A horizontal S-wave, the same idea as the fish but slower.
                var a = sin(w * 1.6f) * 4.0f;
                p.chest.y += a; p.head.y += a * 1.5f; p.hip.y += a * 0.9f;
                p.headRoll = sin(w * 1.6f - 0.8f) * 0.10f;
                p.tailSide = sin(w * 1.6f - 1.4f) * 0.35f;
                p.tailSideCurl = sin(w * 1.6f - 1.4f) * 0.28f;
                break;
            }
            case Gait.hop: {
                // Crouch, launch, glide, land. A hopping animal is airborne for
                // most of the cycle, and the feet have to travel with the body
                // while it is in the air, so they land where the body arrives.
                //
                // The feet touch down in the second half of the cycle, and from
                // the moment they land they must stay over the ground, so they
                // give back the distance the body covers from that point on.
                var hop = max(0, sin(w));
                p.lift = hop * 8.0f;
                p.hip.z += hop * 3.0f; p.chest.z += hop * 4.5f; p.head.z += hop * 5.5f;
                p.squash = -hop * 0.12f;
                // The feet are on the ground only at the end of the cycle, while
                // the body pushes off and flies over them, and while they are
                // down they stay over the ground. The shared helper does exactly
                // this, so the hop uses it rather than working it out again.
                var hl0 = foot(phase + 0.5f, 6, 24); var hr0 = foot(phase + 0.5f, 6, 24);
                var fl0 = foot(phase + 0.5f, 6, 24); var fr0 = foot(phase + 0.5f, 6, 24);
                p.hl = new V3(p.hl.x + hl0.x, p.hl.y, p.hl.z + hl0.z);
                p.hr = new V3(p.hr.x + hr0.x, p.hr.y, p.hr.z + hr0.z);
                p.fl = new V3(p.fl.x + fl0.x, p.fl.y, p.fl.z + fl0.z);
                p.fr = new V3(p.fr.x + fr0.x, p.fr.y, p.fr.z + fr0.z);
                break;
            }
            }
        }

        // The action overrides the gait.
        switch (act) {
        case Act.idle: case Act.purr: case Act.meow: case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: {
            p.head.z += breathe * 0.7f; p.chest.z += breathe * 0.4f;
            p.tailUp += sin(time * 1.7f) * 0.14f; p.tailCurl += sin(time * 1.7f - 0.9f) * 0.1f;
            p.tailSide = sin(time * 1.1f) * 0.3f;
            if (act == Act.meow) {
                // The call: the head lifts and the mouth opens.
                var k = smooth(t / 0.12f) * (1 - smooth((t - 0.8f) / 0.25f));
                p.mouth = k; p.headPitch += 0.3f * k; p.head.z += 3 * k; p.earBack = 0.35f * k;
            } else if (act == Act.purr) {
                p.head.y = sin(time * 40) * 0.5f; p.hip.y = -sin(time * 40) * 0.5f;
            }
            break;
        }
        case Act.sit: {
            sit(ref p);
            break;
        }
        case Act.lieDown: {
            loaf(ref p);
            break;
        }
        case Act.sleep: {
            if (t < 0.45f) { sit(ref p); } else { loaf(ref p); }
            break;
        }
        case Act.loading: {
            sit(ref p);
            p.headRoll = sin(time * 2.6f) * 0.2f; p.head.y = -sin(time * 2.6f) * 2.5f;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-6, 0, 21); p.chest = new V3(6, 0, 23); p.head = new V3(9, 0, 27);
            p.hipR = 18.5f; p.chestR = 18;
            p.headPitch = -0.7f; p.earBack = 0.8f; p.tuck = 1;
            p.tailBase = new V3(-13, 0, -4); p.tailUp = -1.2f; p.tailCurl = 0.62f; p.tailWave = 0;
            break;
        }
        case Act.wake: {
            if (t < 0.12f) { loaf(ref p); } else if (t < 0.65f) { bow(ref p); }
            break;
        }
        case Act.stretch: {
            if (t < 1.1f) { bow(ref p); p.tailUp += sin(time * 6) * 0.1f; }
            break;
        }
        case Act.dig: {
            var dw = time * 13.0f; var l = max(0, sin(dw)); var r = max(0, sin(dw + PI));
            p.hip = new V3(-14, 0, 38 + sin(dw * 2) * 1.2f);
            p.chest = new V3(14, 0, 23 - sin(dw * 2) * 1.0f);
            p.head = new V3(29, sin(dw * 0.5f) * 2.5f, 29 + sin(dw * 2) * 1.5f);
            p.headPitch = -0.35f; p.earBack = 0.25f;
            p.fl = new V3(24 + sin(dw) * 10, 6.5f, 5 + l * 10);
            p.fr = new V3(24 + sin(dw + PI) * 10, -6.5f, 5 + r * 10);
            p.hl = new V3(-18, 8, 5); p.hr = new V3(-18, -8, 5);
            p.tailUp = 1.25f; p.tailSide = sin(dw * 0.5f) * 0.45f;
            break;
        }
        case Act.fall: {
            p.tailUp = 0.5f;
            if (t < 0.8f) { run(ref p); p.head.z += 4; }
            else if (t < 2.15f) {
                var k = sin(time * 9) * 1.5f;
                p.rollX = PI * 0.9f; p.lift = 2;
                p.hip = new V3(-16, 0, 33); p.chest = new V3(12, 0, 34); p.head = new V3(34, 0, 37);
                p.headPitch = -0.85f; p.headYaw = 0.35f * viewSide;
                p.fl = new V3(14 + k, 8, 1); p.fr = new V3(10 - k, -8, 1);
                p.hl = new V3(-20 - k, 8, 1); p.hr = new V3(-16 + k, -8, 1);
                p.tailUp = 0; p.tailCurl = 0.02f;
            } else { loaf(ref p); p.head.z += 8; }
            break;
        }
        }

        // Look toward the pointer, like the other animals do.
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.25f, min(0.25f, look));
        }
        return p;
    }

    /// The bird body plan: an upright body on two legs, with a bobbing head.
    /// A goose carries a long S-curved neck; a rooster is compact with a high tail.
    Pose birdTarget() {
        var p = Pose.Rest;

        // Torso: higher and more upright than a four-legged animal.
        if (birdIsPenguin) {
            p.hip = new V3(-4, 0, 24);
            p.chest = new V3(3, 0, 47);
            p.head = new V3(6, 0, 68);
            p.hipR = 17.0f;
            p.chestR = 16.0f;
            p.headPitch = 0.06f;
        } else if (birdIsOwl) {
            p.hip = new V3(-6, 0, 24);
            p.chest = new V3(3, 0, 43);
            p.head = new V3(5, 0, 61);
            p.hipR = 17.5f;
            p.chestR = 17.5f;
            p.headPitch = 0.04f;
        } else {
            p.hip = new V3(-13, 0, 30);
            p.chest = new V3(9, 0, isGoose ? 46 : 48);
            p.hipR = 15.5f;
            p.chestR = 16.5f;
            p.head = new V3(isGoose ? 18 : 20, 0, isGoose ? 96 : 70);
            p.headPitch = isGoose ? 0.12f : 0.05f;
        }
        p.squash = 0;
        p.lift = 0;
        p.earBack = 0;
        p.headRoll = 0;
        p.headYaw = 0;

        // Legs: birds stand on two legs, so the front pair is dropped.
        p.fl = new V3(6, 6, 4); p.fr = new V3(6, -6, 4);
        float footX = (birdIsPenguin || birdIsOwl) ? -1 : -9;
        p.hl = new V3(footX, 7, 4); p.hr = new V3(footX, -7, 4);

        // Tail feathers angle up behind the bird.
        p.tailBase = new V3(-11, 0, 8);
        p.tailUp = isGoose ? 0.35f : 0.95f;
        p.tailCurl = 0.08f;
        p.tailSide = 0;
        p.tailSideCurl = 0;
        p.tailWave = 0.35f;
        p.eyeOpen = 1;

        // A walking bird bobs its head and body with each step.
        float step = phase * 2 * PI;
        float bob = 0;
        float stride = 0;
        switch (act) {
        case Act.walk: case Act.drag: {
            bob = (float)(sin(step * 2)) * 2.2f;
            stride = (float)(sin(step)) * 7;
            break;
        }
        case Act.run: {
            bob = abs((float)(sin(step))) * 3.4f;
            stride = (float)(sin(step)) * 10;
            break;
        }
        case Act.idle: case Act.sit: case Act.loading: {
            bob = (float)(sin(time * 2.2f)) * 0.9f;
            break;
        }
        case Act.sleep: {
            bob = (float)(sin(time * 1.4f)) * 0.5f;
            break;
        }
        default: {
            bob = (float)(sin(time * 2.4f)) * 1.2f;
            break;
        }
        }
        p.chest.z += bob;
        p.head.z += bob * 1.6f;
        p.hip.z += bob * 0.3f;
        // The head leads the stride slightly, which is how birds actually walk.
        p.head.x += stride * 0.35f;
        p.chest.x += stride * 0.18f;
        // A bird's legs step in opposite directions, so each one has to give
        // back the distance the body covers, or the foot skates along the
        // branch. The leg only reaches a little, so the touch down is short.
        //
        // Each leg is planted for half of the cycle, so the shared helper is
        // asked for a half-length stance by running the foot at twice the rate.
        var fl0 = foot(phase * 2, 0, 9, 2); var fr0 = foot(phase * 2 + 1, 0, 9, 2);
        var hl0 = foot(phase * 2 + 1, 0, 9, 2); var hr0 = foot(phase * 2, 0, 9, 2);
        p.fl.x += stride + fl0.x; p.fr.x -= stride - fr0.x;
        p.hl.x -= stride + hl0.x; p.hr.x += stride - hr0.x;
        p.fl.z = max(0, sin(step) * 5); p.fr.z = max(0, sin(step + PI) * 5);
        p.hl.z = max(0, sin(step + PI) * 5); p.hr.z = max(0, sin(step) * 5);
        if (birdIsPenguin && (act == Act.walk || act == Act.run)) {
            var wad = sin(step);
            p.headRoll = wad * 0.22f;
            p.chest.y += wad * 2.5f;
            p.head.y += wad * 4.0f;
        }
        if (birdIsOwl && act == Act.idle) {
            p.headRoll = sin(time * 1.4f) * 0.14f;
        }

        switch (act) {
        case Act.sit: {
            // A sitting bird folds its legs under its body.
            if (birdIsPenguin) {
                p.hip = new V3(-4, 0, 20); p.chest = new V3(3, 0, 42); p.head = new V3(6, 0, 62);
            } else if (birdIsOwl) {
                p.hip = new V3(-5, 0, 20); p.chest = new V3(3, 0, 39); p.head = new V3(5, 0, 56);
            } else {
                p.hip = new V3(-10, 0, 20); p.chest = new V3(8, 0, isGoose ? 40 : 38);
                p.head = new V3(isGoose ? 14 : 16, 0, isGoose ? 76 : 56);
            }
            p.fl = new V3(12, 6, 4); p.fr = new V3(12, -6, 4);
            p.hl = new V3(2, 9, 4); p.hr = new V3(2, -9, 4);
            break;
        }
        case Act.lieDown: {
            // Resting on the ground: the neck folds down and the body settles.
            p.hip = new V3(-14, 0, 14); p.chest = new V3(8, 0, isGoose ? 22 : 20);
            p.head = new V3(isGoose ? 20 : 22, 0, isGoose ? 30 : 28);
            p.headPitch = isGoose ? 0.35f : 0.2f;
            p.hipR = 14.5f; p.chestR = 15;
            break;
        }
        case Act.sleep: {
            if (t < 0.5f) {
                p.hip = new V3(-10, 0, 20); p.chest = new V3(8, 0, isGoose ? 40 : 38);
                p.head = new V3(isGoose ? 14 : 16, 0, isGoose ? 74 : 54);
                p.fl = new V3(12, 6, 4); p.fr = new V3(12, -6, 4);
                p.hl = new V3(2, 9, 4); p.hr = new V3(2, -9, 4);
            } else {
                p.hip = new V3(-14, 0, 13); p.chest = new V3(8, 0, isGoose ? 21 : 19);
                p.head = new V3(isGoose ? 20 : 22, 0, isGoose ? 28 : 26);
                p.headPitch = isGoose ? 0.4f : 0.24f;
                p.hipR = 14; p.chestR = 14.5f;
            }
            break;
        }
        case Act.wake: {
            var k = smooth(t / 0.6f);
            p.head.z += 10 * k;
            p.headPitch = 0.2f - 0.14f * k;
            break;
        }
        case Act.stretch: {
            // A bird stretches by standing tall and shaking out its wings.
            var k = sin(min(1, t) * PI);
            p.chest.z += 5 * k;
            p.head.z += 9 * k;
            p.head.x += 3 * k;
            p.tailUp += 0.25f * k;
            break;
        }
        case Act.meow: {
            // A bird's call: the head thrusts forward and the beak opens.
            var k = smooth(t / 0.12f) * (1 - smooth((t - 0.85f) / 0.25f));
            p.mouth = k;
            p.head.x += 5 * k;
            p.head.z += 4 * k;
            p.headPitch = 0.05f - 0.2f * k;
            break;
        }
        case Act.purr: {
            var k = smooth(t / 0.15f) * (1 - smooth((t - 1.6f) / 0.35f));
            p.head.x += 4 * k;
            p.head.z += 6 * k;
            p.headPitch = 0.05f - 0.28f * k;
            break;
        }
        case Act.roll: {
            p.rollY = rollAngle;
            p.hip = new V3(-8, 0, 22); p.chest = new V3(8, 0, isGoose ? 28 : 26);
            p.head = new V3(12, 0, isGoose ? 44 : 36);
            p.hipR = 15; p.chestR = 15;
            break;
        }
        case Act.loading: {
            p.headRoll = sin(time * 2.6f) * 0.16f;
            p.head.x += 3;
            break;
        }
        }

        // Look toward the pointer, like the other animals do.
        var look = wrapAngle(-PI / 2 - heading);
        if (act == Act.idle || act == Act.walk || act == Act.run) {
            p.headYaw = max(-0.3f, min(0.3f, look));
        }
        return p;
    }

    /// A goose is the long-necked one; a rooster is the compact one.
}
