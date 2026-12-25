using System;
using System.Collections.Generic;
using static System.Math;

enum Glow { bolt, flame, flake, star, ring, smoke, rock, core }

// Exactly three float4s, shared by the two GPU backends.
struct Spark
{
    public V4 ab, color, shape;
    public Spark(P2 a, P2 b, double r, double end, V4 color, Glow kind, double turn = 0)
    {
        ab = new V4((float)a.x, (float)a.y, (float)b.x, (float)b.y);
        this.color = color;
        shape = new V4((float)r, (float)end, (float)kind, (float)turn);
    }
}

/// Simulation in points with Y up. A fixed seed is used only for the inspector and exported images.
sealed class Powers
{
    sealed class Bit
    {
        public P2 p, v;
        public double age, life, r, grow, turn, spin, fall, floor;
        public Glow kind;
        public V4 color;
    }
    sealed class Arc { public P2[] points; public double age, life, width; public V4 color; }
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Arc> arcs = new List<Arc>();
    readonly List<(P2 p, double time, bool on)> trail = new List<(P2, double, bool)>();
    readonly double[,] noise = new double[4,64];
    double clock, owed, nextIdle = 1.5, strandAt;
    Power kind;
    string id;
    V4 main, second;
    ulong state;
    public Powers(ulong? seed = null) { state = seed ?? (ulong)DateTime.UtcNow.Ticks; }
    ulong Next() => state = unchecked(state * 6364136223846793005UL + 1442695040888963407UL);
    // Swift uses a closed 53-bit range. Reject the biased tail of x * (2^53 + 1)
    // or a single extra draw would shift all later particles in a sprite sheet.
    double R(double a, double b)
    {
        const ulong limit = (1UL << 53) + 1;
        ulong x, low;
        do { x = Next(); low = unchecked((x << 53) + x); } while (low < unchecked(0UL - limit) % limit);
        ulong high = (x >> 11) + (low < x ? 1UL : 0UL);
        return a + (b - a) * (high / 9007199254740992.0);
    }
    static V4 Alpha(V4 c, double a) { c.w *= (float)Min(1, Max(0, a)); return c; }

    public void Clear()
    {
        bits.Clear(); arcs.Clear(); trail.Clear();
        clock = owed = strandAt = 0; nextIdle = 1.5;
    }
    public void Step(double dt, Style s, P2 feet, double k, Act act, float heading, Act? cue, bool inPlace = false, bool quiet = false)
    {
        var power = s.animal == Animal.picture ? Power.none : s.hero;
        if (power != kind || id != s.id) { Clear(); kind = power; id = s.id; }
        if (power == Power.none || k <= 0) return;
        main = Style.Vec(s.accent); second = Style.Vec(s.accessoryColor);
        var dir = Rig.ProjectGround(M.cos(heading), M.sin(heading));
        double dx = dir.x * k, dy = dir.y * k, drift = inPlace && act == Act.run ? -420 * dt : 0;
        clock += dt;
        double drag = Exp(-2.2 * dt);
        void Drift(ref P2 p) { p.x += dx * drift; p.y += dy * drift; }
        foreach (var b in bits)
        {
            b.age += dt; b.v.y -= b.fall * k * dt;
            b.p.x += b.v.x * dt; b.p.y += b.v.y * dt; Drift(ref b.p);
            if (b.fall > 0 && b.p.y < b.floor) { b.p.y = b.floor; b.v.y *= -0.35; b.v.x *= 0.6; }
            b.v.x *= drag; if (b.fall == 0) b.v.y *= drag;
            b.r += b.grow * k * dt; b.turn += b.spin * dt;
        }
        bits.RemoveAll(b => b.age >= b.life || b.r <= 0);
        foreach (var a in arcs)
        {
            a.age += dt;
            for (int j = 0; j < a.points.Length; j++) Drift(ref a.points[j]);
        }
        arcs.RemoveAll(a => a.age >= a.life);
        for (int i = 0; i < trail.Count; i++) { var x = trail[i]; Drift(ref x.p); trail[i] = x; }
        trail.RemoveAll(x => clock - x.time > 0.34);
        if (quiet) return;

        var last = trail.Count > 0 ? trail[trail.Count - 1].p : feet;
        double xDiff = feet.x - last.x, yDiff = feet.y - last.y, dist = M.hypot(xDiff, yDiff);
        bool fast = act == Act.run || (act == Act.walk || act == Act.drag) && dist / Max(dt, 0.001) / k > 170;
        trail.Add((feet, clock, fast));
        if (fast && kind != Power.lightning && dist < 600)
        {
            owed += Min(16, dist / k / (kind == Power.fire ? 3.2 : kind == Power.shadow ? 4.5 : 6) + 0.25);
            while (owed >= 1)
            {
                owed--;
                double u = R(0, 1);
                var p = new P2(last.x + xDiff * u + R(-9, 9) * k, last.y + yDiff * u + R(8, 48) * k);
                switch (kind)
                {
                    case Power.fire: Flame(p, k); break;
                    case Power.ice:
                        if (R(0, 1) < 0.55) Emit(p, R(-20, 20)*k, R(-25, 15)*k, R(0.6, 1.1), R(3, 6.5)*k, -1, R(0, 3), R(-2, 2), Glow.flake, main);
                        else Emit(new P2(p.x, feet.y + R(-2, 5)*k), 0, 0, 0.9, R(4, 8)*k, -4, 0, 0, Glow.smoke, Alpha(Style.Vec("EAF8FF"), 0.55));
                        break;
                    case Power.quake:
                        if (R(0, 1) < 0.35) Rock(new P2(p.x, feet.y + 3*k), k, R(-60, 60)*k, R(60, 150)*k, feet.y + R(-6, 4)*k);
                        else Emit(new P2(p.x, feet.y + R(0, 6)*k), R(-14, 14)*k, R(5, 24)*k, 0.55, R(4, 8)*k, 12, 0, 0, Glow.smoke, Alpha(Style.Vec("CBB79C"), 0.5));
                        break;
                    case Power.shadow: Smoke(p, k); break;
                    case Power.stars: Emit(p, R(-18, 18)*k, R(-18, 18)*k, R(0.5, 1), R(6, 13)*k, -7, R(-0.4, 0.4), R(-1, 1), Glow.star, R(0, 1) < 0.65 ? main : second); break;
                }
            }
        }
        if (kind == Power.lightning && fast && clock - strandAt > 0.045)
        {
            strandAt = clock;
            for (int n = 0; n < 4; n++) for (int i = 0; i < 64; i++) noise[n,i] = R(-1, 1);
        }
        if (cue == Act.leftPaw || cue == Act.rightPaw || cue == Act.bothPaws)
            Burst(new P2(feet.x + dx * 33, feet.y + dy * 33), k, cue == Act.bothPaws ? 1.5 : 1, feet.y);
        if (cue == Act.meow || cue == Act.fall) Burst(new P2(feet.x, feet.y + 30*k), k, 1.3, feet.y);
        if ((act == Act.idle || act == Act.sit) && clock > nextIdle)
        {
            nextIdle = clock + R(0.35, 1.1);
            int side = (Next() & 1) == 0 ? 1 : -1;
            var p = new P2(feet.x + side * R(16, 34)*k, feet.y + (30 + R(-18, 26))*k);
            switch (kind)
            {
                case Power.lightning: Bolt(p, new P2(p.x + side*R(8, 20)*k, p.y + R(-20, 20)*k), k, 0.16, (Next() & 1) == 0 ? main : second, k); break;
                case Power.fire: Flame(p, k * 0.7); break;
                case Power.ice: Emit(new P2(p.x, p.y + 26*k), R(-6, 6)*k, -22*k, 1.6, 4*k, -1.5, 0, 1, Glow.flake, main); break;
                case Power.shadow: Smoke(new P2(p.x, feet.y + 6*k), k * 0.8); break;
                case Power.stars: Emit(p, 0, 9*k, 0.9, 9*k, -5, 0, 0.8, Glow.star, main); break;
            }
        }
    }
    Bit Emit(P2 p, double x, double y, double life, double r, double grow, double turn, double spin, Glow kind, V4 color)
    {
        var b = new Bit { p = p, v = new P2(x, y), life = life, r = r, grow = grow, turn = turn, spin = spin, kind = kind, color = color };
        bits.Add(b); return b;
    }
    Bit Flame(P2 p, double k) => Emit(p, R(-14, 14)*k, R(28, 85)*k, R(0.3, 0.62), R(9, 17)*k, -20, 0, 0, Glow.flame, R(0, 1) < 0.6 ? main : second);
    Bit Smoke(P2 p, double k)
    {
        var color = Alpha(R(0, 1) < 0.7 ? second : main, 0.55);
        return Emit(p, R(-16, 16)*k, R(2, 26)*k, R(0.5, 0.95), R(9, 16)*k, 12, R(0, 6), R(-2, 2), Glow.smoke, color);
    }
    void Rock(P2 p, double k, double vx, double vy, double floor)
    {
        var b = Emit(p, vx, vy, R(0.55, 0.9), R(4, 8)*k, -1, R(0, 6), R(-9, 9), Glow.rock, Style.Vec("8B7B6B"));
        b.floor = floor; b.fall = 620;
    }
    void Bolt(P2 a, P2 b, double width, double life, V4 color, double k)
    {
        double x = b.x - a.x, y = b.y - a.y, len = Max(1, M.hypot(x, y));
        var pts = new P2[8];
        for (int i = 0; i <= 7; i++)
        {
            double j = i == 0 || i == 7 ? 0 : R(-1, 1) * Min(9*k, len*0.2);
            pts[i] = new P2(a.x + x*i/7 - y/len*j, a.y + y*i/7 + x/len*j);
        }
        arcs.Add(new Arc { points = pts, width = width, life = life, color = color });
    }
    void Burst(P2 p, double k, double big, double floor)
    {
        void Around(int count, Action<double,int> emit)
        {
            double off = R(0, 6); int n = (int)(count*big);
            for (int i = 0; i < n; i++) emit(off + i*2*PI/n + R(-0.2, 0.2), i);
        }
        switch (kind)
        {
            case Power.lightning:
                Around(7, (a,i) => { double l = R(26, 52)*k*big; Bolt(p, new P2(p.x + Cos(a)*l, p.y + Sin(a)*l*0.75), 1.5*k, R(0.14, 0.3), i%2 == 0 ? main : second, k); });
                Emit(p, 0, 0, 0.22, 6*k, 130*big, 0, 0, Glow.ring, main); break;
            case Power.fire:
                Around(16, (a,i) => Flame(p,k).v = new P2(Cos(a)*R(50,130)*k*big, Sin(a)*R(30,80)*k*big + 35*k)); break;
            case Power.ice:
                Around(8, (a,i) => { double l = R(16,30)*k*big; arcs.Add(new Arc { points = new[] {p, new P2(p.x + Cos(a)*l, p.y + Sin(a)*l*0.7)}, life = 0.4, width = 2.6*k, color = main }); });
                Around(8, (a,i) => Emit(p, Cos(a)*R(40,110)*k, Sin(a)*R(30,80)*k + 20*k, 0.75, R(4,7)*k, -3, 0, R(-4,4), Glow.flake, main)); break;
            case Power.quake:
                for (int i = 0; i < 2; i++) Emit(p, 0, 0, 0.42 + i*0.14, (4 - 2*i)*k + 1, (120 - 35*i)*big, 0, 0, Glow.ring, i == 0 ? main : second);
                Around(9, (a,i) => Rock(p, k, Cos(a)*R(50,130)*k, R(110,230)*k*big, floor + R(-10,4)*k)); break;
            case Power.shadow:
                Around(12, (a,i) => Smoke(p,k).v = new P2(Cos(a)*R(40,100)*k*big, Sin(a)*R(25,60)*k*big)); break;
            case Power.stars:
                Around(12, (a,i) => Emit(p, Cos(a)*R(60,150)*k*big, Sin(a)*R(50,110)*k*big, R(0.45,0.8), R(8,15)*k, -9, R(-0.5,0.5), R(-2,2), Glow.star, i%3 == 0 ? second : main)); break;
        }
    }

    public List<Spark> Sparks(double k)
    {
        var result = new List<Spark>();
        if (kind == Power.lightning && trail.Count > 2 && strandAt > 0)
        {
            // Resample by distance so strands have the same spacing at all speeds.
            var path = new List<(P2 p, double fade)>();
            double carry = 0;
            for (int i = trail.Count - 1; i > 0 && path.Count < 62; i--)
            {
                if (!trail[i].on) continue;
                var a = trail[i].p; var b = trail[i-1].p;
                double dx = b.x - a.x, dy = b.y - a.y, length = M.hypot(dx,dy);
                if (length <= 0.01 || length >= 900) continue;
                while (carry <= length && path.Count < 62)
                {
                    path.Add((new P2(a.x + dx*carry/length, a.y + dy*carry/length), Max(0, 1 - (clock - trail[i].time)/0.34)));
                    carry += 13*k;
                }
                carry -= length;
            }
            var heights = new[] {50,34,20,8};
            for (int n = 0; n < 4; n++)
            {
                P2 At(int i)
                {
                    double spread = Min(1, i/3.0); var p = path[i].p;
                    return new P2(p.x + noise[(n+1)%4,i]*6*k*spread, p.y + (heights[n] + noise[n,i]*11*spread)*k);
                }
                for (int i = 0; i+1 < path.Count && path[i].fade > 0.02; i++)
                {
                    double f = path[i].fade, w = (n == 1 ? 3 : 2)*k;
                    var color = Alpha(n%2 == 0 ? main : second, f*1.6);
                    result.Add(new Spark(At(i), At(i+1), w*f, w*path[i+1].fade, color, Glow.bolt));
                    if (i > 1 && Abs(noise[(n+2)%4,i]) > 0.86)
                    {
                        var q = At(i);
                        result.Add(new Spark(q, new P2(q.x + noise[n,i+1]*18*k, q.y + noise[(n+3)%4,i]*20*k), 1.1*k*f, 0.3*k, color, Glow.bolt));
                    }
                }
            }
        }
        foreach (var b in bits)
            result.Add(new Spark(b.p, b.p, b.r, b.r, Alpha(b.color, (1 - b.age/b.life)*(b.kind == Glow.smoke ? 1.2 : 2.2)), b.kind, b.turn));
        foreach (var a in arcs)
        {
            int n = a.points.Length - 1;
            double Width(int i) => a.width * (1 - 0.8*i/n);
            for (int i = 0; i < n; i++) result.Add(new Spark(a.points[i], a.points[i+1], Width(i), Width(i+1), Alpha(a.color, (1 - a.age/a.life)*1.8), Glow.bolt));
        }
        // White centres go last to keep the joints luminous.
        int count = result.Count;
        for (int i = 0; i < count; i++) if (result[i].shape.z == (float)Glow.bolt)
        { var core = result[i]; core.shape.z = (float)Glow.core; result.Add(core); }
        return result;
    }
}

sealed class PowerFrames
{
    Powers powers;
    Style style;
    Act action;
    float angle;
    int step;
    public List<Spark> Sample(Style s, Act act, float heading, float t)
    {
        if (s.hero == Power.none || s.animal == Animal.picture) return null;
        int target = (int)Math.Round(t * 60, MidpointRounding.AwayFromZero) + (act == Act.run ? 60 : 0);
        if (s != style || action != act || angle != heading || target < step)
        {
            powers = new Powers(1); style = s; action = act; angle = heading; step = -1;
        }
        while (step < target)
        {
            step++;
            powers.Step(1.0/60, s, new P2(Rig.OriginX, Rig.OriginY), 1, act, heading, step == 0 ? act : (Act?)null, true);
        }
        return powers.Sparks(1);
    }
}
