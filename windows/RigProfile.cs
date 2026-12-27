using static M;

sealed partial class Rig
{
    float ProfileBody(Style s, SpeciesProfile prof, bool portrait, bool bones)
    {
        if (!portrait) {
            // Torso
            Add(pose.hip, hr, pose.chest, cr, Part.body, k: 0, up: dorsal);

            // Neck
            var neckLen = prof.neck;
            if (neckLen > 1.15f) {
                // A long neck is a chain of links that tapers towards the head.
                var c = pose.chest; var h = pose.head;
                var n = 4;
                for (int i = 1; i <= n; i++) {
                    var t0 = (float)(i - 1) / (float)(n); var t1 = (float)(i) / (float)(n);
                    var p0 = V3.Mix(c, h, t0); var p1 = V3.Mix(c, h, t1);
                    var r0 = cr * (0.85f - 0.12f * t0); var r1 = cr * (0.85f - 0.12f * t1);
                    Add(p0, max(r0, 5 * hs), p1, max(r1, 4.4f * hs), Part.neck, k: 4, up: dorsal, t0: t0, t1: t1);
                }
            } else if (neckLen < 0.8f) {
                // A short neck is a single stub between the chest and the head.
                Add(pose.chest, cr * 0.9f, V3.Mix(pose.chest, pose.head, 0.55f), 12 * hs * neckLen, Part.neck, k: 8, up: dorsal);
            } else {
                Add(pose.chest, cr * 0.92f, V3.Mix(pose.chest, pose.head, 0.6f), 13 * hs, Part.neck, k: 9, up: dorsal);
            }
        }

        // Head
        var (radius, headLen) = prof.head switch {
            HeadShape.wedge => (15.5f, 7f),
            HeadShape.flat => (15f, 4.5f),
            HeadShape.@long => (13.5f, 4f),
            HeadShape.blunt => (14.5f, 4f),
            _ => (16f, 3f)
        };
        var headR = radius * hs;
        Add(H(-headLen, 0, 1.5f), headR, H(headLen, 0, -2.5f), headR * 0.88f, Part.head, k: 7, up: U);

        // Muzzle
        switch (prof.muzzle) {
        case MuzzleShape.soft: {
            Add(H(7, 0, -5), 9 * hs, H(14, 0, -6), 6.5f * hs, Part.muzzle, k: 3.5f, up: U);
            break;
        }
        case MuzzleShape.@long: {
            Add(H(7, 0, -4), 8 * hs, H(21, 0, -6), 4.0f * hs, Part.muzzle, k: 3.0f, up: U);
            break;
        }
        case MuzzleShape.blunt: {
            Add(H(7, 0, -5), 8.5f * hs, H(13.5f, 0, -6), 6.5f * hs, Part.muzzle, k: 3.0f, up: U);
            break;
        }
        case MuzzleShape.disc: {
            Add(H(9, 0, -4.5f), 9.5f * hs, H(17, 0, -5.5f), 8.2f * hs, Part.snout, k: 2.5f, up: U);
            break;
        }
        case MuzzleShape.beak: {
            Add(H(8, 0, -2.5f), 4.6f * hs, H(21, 0, -5.5f), 0.9f * hs, Part.beak, k: 1.2f, up: U);
            break;
        }
        }

        // Ears
        var e = s.ears; var earBack = pose.earBack;
        foreach (var side in Sides) {
            switch (prof.ears) {
            case EarShape.tiny: {
                Add(H(-2, side * 10, 9), 4.0f * e, H(-3 - 2 * earBack, side * 11.5f, 12), 3.4f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case EarShape.round: {
                Add(H(-2, side * 12, 12), 7 * e, H(-3 - 4 * earBack, side * 14, 17), 7 * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case EarShape.bigEars: {
                Add(H(-3, side * 15, 11), 12 * e, H(-5 - 5 * earBack, side * 19, 15), 11 * e, Part.ear, k: 3, up: F, side: side);
                break;
            }
            case EarShape.floppy: {
                Add(H(-2, side * 11, 10), 6.2f * e, H(-4 - 5 * earBack, side * 15.5f, 12.5f), 4.0f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case EarShape.@long: {
                Add(H(-3, side * 9, 10), 6.5f * e, H(-3 - 3 * earBack, side * 11.5f, 22 * e), 5.4f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case EarShape.tufted: {
                Add(H(-2, side * 10, 10), 6.0f * e, H(-3 - 3 * earBack, side * 12, 19), 5.0f * e, Part.ear, k: 2, up: F, side: side);
                break;
            }
            case EarShape.pointy: {
                var tall = (24 - 6 * earBack) * e * (1 - pose.tuck * 0.55f);
                var mid = H(-2.5f - 4 * earBack, side * (11 + 2 * earBack), 9 + tall * 0.5f);
                var tip = H(-4 - 11 * earBack, side * (13 + 6 * earBack), 9 + tall);
                Add(H(-2, side * 9, 7), 10.5f, mid, 6.9f, Part.ear, k: 6, up: F, t0: 0, t1: 0.5f, side: side);
                Add(mid, 6.9f, tip, 1.5f + pose.tuck * 3, Part.ear, k: 5, up: F, t0: 0.5f, t1: 1, side: side);
                break;
            }
            }
        }

        if (prof.aspect == Aspect.insect) {
            foreach (var side in Sides) {
                Add(H(2, side * 5, 10), 1.2f, H(10, side * 9, 22), 0.6f, Part.claw, k: 1, up: U);
            }
        }

        if (!portrait) {
            // Legs
            void leg(V3 root, V3 paw, bool front) {
                float bend = front ? -2 : 4;
                var knee = V3.Mix(root, paw, 0.52f) + new V3(bend, 0, 0);
                var foot = paw + new V3(3.2f, 0, 0);
                float r = prof.legs == LegStyle.hoofed ? 3.6f : (prof.legs == LegStyle.tiny ? 4.6f : 7.6f);
                float r2 = prof.legs == LegStyle.hoofed ? 2.4f : (prof.legs == LegStyle.tiny ? 3.4f : 5.6f);
                if (prof.legs == LegStyle.hoofed) {
                    Add(root, r, knee, r2, front ? Part.foreleg : Part.hindleg, k: 3, t1: 0.5f);
                    Add(knee, r2, paw, r2 * 0.8f, front ? Part.forelow : Part.hindlow, k: 2, t0: 0.5f);
                    Add(paw, r2 * 1.2f, foot, r2 * 1.1f, Part.hoof, k: 1.2f);
                } else {
                    Add(root, r, knee, r2, front ? Part.foreleg : Part.hindleg, k: 6, t1: 0.5f);
                    Add(knee, r2, paw, r2 * 0.9f, front ? Part.forelow : Part.hindlow, k: 4, t0: 0.5f);
                    Add(paw, r2 * 0.9f, foot, r2 * 0.9f, Part.paw, k: 2);
                }
                if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(knee), Flat(paw), Flat(foot) }); }
            }

            switch (prof.aspect) {
            case Aspect.quadruped: {
                // The pose already lifts the body to match the leg length, so the legs
                // simply reach down from where the body sits.
                var fl = pose.fl; var fr = pose.fr; var hl = pose.hl; var hr2 = pose.hr;
                leg(pose.chest + new V3(0, 6, -3), fl, front: true);
                leg(pose.chest + new V3(0, -6, -3), fr, front: true);
                leg(pose.hip + new V3(-1, 7, -3), hl, front: false);
                leg(pose.hip + new V3(-1, -7, -3), hr2, front: false);
                break;
            }
            case Aspect.bird: {
                // Two slender legs with three forward toes and one back toe.
                foreach (var side in Sides) {
                    var paw = side > 0 ? pose.hl : pose.hr;
                    var root = pose.hip + new V3(2, side * 5.5f, -6);
                    var ankle = new V3(paw.x - 1, paw.y, paw.z + 3.5f);
                    Add(root, 3.6f, ankle, 2.3f, Part.beak, k: 2);
                    Add(ankle, 2.3f, new V3(paw.x, paw.y, max(paw.z, 1.6f)), 2.0f, Part.beak, k: 1.5f);
                    var fx = paw.x; var fy = paw.y; float fz = 1.4f;
                    for (int t = -1; t <= 1; t++) { Add(new V3(fx, fy, fz), 1.5f, new V3(fx + 8.5f, fy + t * 3.6f, fz - 0.4f), 0.8f, Part.beak, k: 1); }
                    Add(new V3(fx, fy, fz), 1.3f, new V3(fx - 4.5f, fy, fz - 0.2f), 0.7f, Part.beak, k: 1);
                }
                break;
            }
            case Aspect.fish: case Aspect.cetacean: {
                // No legs: the front pair becomes pectoral fins and the rear pair pelvic fins.
                foreach (var side in Sides) {
                    var p = pose.hip + new V3(-1, side * 7, -3);
                    Add(p, 5.5f, p + new V3(-6, side * 5, -7), 2.2f, Part.fin, k: 3, up: new V3(0, 0, 1));
                }
                break;
            }
            case Aspect.serpent: {
                // Short splayed legs along the belly.
                for (int i = 0; i < 4; i++) {
                    var p = (i < 2 ? pose.chest : pose.hip) + new V3(i < 2 ? 0 : -6, i % 2 == 0 ? 7 : -7, -6);
                    float spread = i % 2 == 0 ? 1 : -1;
                    var back = StepBack((float)(i) * 0.25f);
                    Add(p, 3.4f, p + new V3(2 - back, spread * 7, -4), 2.4f, i < 2 ? Part.foreleg : Part.hindleg, k: 2);
                }
                break;
            }
            case Aspect.arachnid: {
                // Eight jointed legs, four to a side, fanning outwards.
                for (int i = 0; i < 4; i++) {
                    float side = i < 2 ? 1 : -1;
                    var k = (float)(i % 2);
                    var root = pose.hip + new V3(4 - k * 5, side * (hr * 0.62f), 0 + k * 3);
                    var knee = root + new V3(-4 - k * 3, side * (11 + k * 4), -3);
                    var back = StepBack(k * 0.5f + (side > 0 ? 0 : 0.25f));
                    var foot = root + new V3(-9 - k * 4 - back, side * (22 + k * 6), 1);
                    Add(root, 3.2f, knee, 2.2f, Part.foreleg, k: 2, t1: 0.5f);
                    Add(knee, 2.2f, foot, 1.2f, Part.forelow, k: 1.5f, t0: 0.5f);
                    if (bones) { frame.bones.Add(new V2[] { Flat(root), Flat(knee), Flat(foot) }); }
                }
                break;
            }
            case Aspect.insect: {
                // Six legs, three to a side.
                for (int i = 0; i < 3; i++) {
                    float side = i < 2 ? 1 : -1;
                    var k = (float)(i % 2);
                    var root = pose.hip + new V3(2 - k * 3, side * (hr * 0.55f), -1);
                    var back = StepBack(k * 0.5f + (side > 0 ? 0 : 0.25f));
                    var foot = root + new V3(-4 - k * 2 - back, side * (16 + k * 4), -2);
                    Add(root, 2.6f, foot, 1.4f, Part.foreleg, k: 1.5f);
                }
                break;
            }
            case Aspect.cephalopod: {
                // A rounded mantle with eight radiating arms.
                Add(pose.hip + new V3(-4, 0, 4), 13 * s.chub, pose.chest + new V3(4, 0, 3), 13 * s.chub, Part.body, k: 5, up: dorsal);
                for (int i = 0; i < 8; i++) {
                    var a = (float)(i) / 8 * 2 * PI;
                    var root = pose.chest + new V3(4, 0, 0);
                    var mid = root + new V3(cos(a) * 10, sin(a) * 13, -3);
                    var tip = mid + new V3(cos(a) * 6, sin(a) * 8, -6);
                    Add(root, 3.4f, mid, 2.4f, Part.fin, k: 2, up: new V3(0, 0, 1));
                    Add(mid, 2.4f, tip, 1.2f, Part.fin, k: 1.5f, up: new V3(0, 0, 1));
                }
                break;
            }
            case Aspect.jelly: {
                // A pulsing bell with trailing tentacles.
                Add(pose.chest + new V3(0, 0, 6), 13 * s.chub, pose.hip + new V3(0, 0, -4), 9 * s.chub, Part.body, k: 5, up: dorsal);
                for (int i = 0; i < 6; i++) {
                    float side = i < 3 ? 1 : -1;
                    var k = (float)(i % 3);
                    var root = pose.hip + new V3(k * 2, side * (4 + k * 3), -4);
                    Add(root, 1.8f, root + new V3(-3 + k * 2, side * 2, -16), 0.8f, Part.fin, k: 1.5f, up: new V3(0, 0, 1));
                }
                break;
            }
            }

            // Wings
            if (prof.aspect == Aspect.bird || prof.aspect == Aspect.insect) {
                var flap = (pose.fl.z + pose.fr.z) * 0.45f;
                foreach (var side in Sides) {
                    var shoulder = pose.chest + new V3(-1, side * (cr * 0.72f), 3);
                    var mid = V3.Mix(pose.chest, pose.hip, 0.55f) + new V3(0, side * (hr * 0.86f), 1 + flap);
                    var tip = pose.hip + new V3(-9, side * (hr * 0.62f), -1 + flap * 1.4f);
                    if (prof.aspect == Aspect.insect) {
                        // A butterfly's wings are broad and flat, and they beat fast.
                        var beat = sin(pose.fl.z * 2.2f) * 6;
                        Add(shoulder, 5.0f, shoulder + new V3(-6, side * (20 + beat), 4), 2.6f, Part.fin, k: 2, up: new V3(0, side, 0));
                        Add(shoulder, 5.0f, shoulder + new V3(-2, side * (17 + beat), -8), 2.6f, Part.fin, k: 2, up: new V3(0, side, 0));
                    } else if (System.Array.IndexOf(prof.extras, Extra.pointedWings) >= 0) {
                        var wrist = V3.Mix(pose.chest, pose.hip, 0.68f) + new V3(-4, side * (hr * 0.80f), 1 + flap * 1.2f);
                        var point = pose.hip + new V3(-16, side * (hr * 0.46f), -2 + flap * 1.8f);
                        Add(shoulder, 6.4f, wrist, 4.4f, Part.body, k: 3.5f, up: new V3(0, side, 0), t0: 0, t1: 0.5f, side: side);
                        Add(wrist, 4.4f, point, 0.9f, Part.body, k: 2, up: new V3(0, side, 0), t0: 0.5f, t1: 1);
                    } else {
                        Add(shoulder, 7.2f, mid, 6.0f, Part.body, k: 4, up: new V3(0, side, 0), t0: 0, t1: 0.55f, side: side);
                        Add(mid, 6.0f, tip, 2.4f, Part.body, k: 2.5f, up: new V3(0, side, 0), t0: 0.55f, t1: 1, side: side);
                    }
                }
            }

            // Tail
            var tailKind = s.resolvedTail;
            if (System.Array.IndexOf(prof.extras, Extra.forkedTail) >= 0) {
                var root = pose.hip + pose.tailBase;
                var dir = new V3(-cos(pose.tailUp) * cos(pose.tailSide), cos(pose.tailUp) * sin(pose.tailSide), sin(pose.tailUp));
                var len = 52 * s.tail * prof.tailLen;
                var mid = root + dir * (len * 0.22f);
                Add(root, 5.0f, mid, 2.6f, Part.tail, k: 2, up: new V3(-1, 0, 0));
                foreach (var side in Sides) {
                    var spread = new V3(0, side * 9.5f, 0);
                    var a = root + spread * 0.5f + dir * (len * 0.25f);
                    var b = root + spread + dir * (len * 0.95f);
                    Add(a, 4.0f, b, 0.8f, Part.tail, k: 1.8f, up: new V3(-1, 0, 0), t0: 0.3f, t1: 1);
                    tailPts.Add((b, 0.8f, 1));
                }
            } else if (tailKind == TailKind.puff) {
                var n = pose.hip + new V3(-hr * 0.95f, 0, 4);
                float pr = 7 * s.tail;
                Add(n, pr, n + new V3(-1, 0, 1), pr, Part.tail, k: 1);
            } else {
                var tp = pose.hip + pose.tailBase;
                var n = 16; var seg = 60 * s.tail * prof.tailLen / (float)(n);
                var el = pose.tailUp;
                for (int i = 0; i < n; i++) {
                    var t0 = (float)(i) / (float)(n); var t1 = (float)(i + 1) / (float)(n);
                    var dir = new V3(-cos(el) * cos(pose.tailSide), cos(el) * sin(pose.tailSide), sin(el));
                    var q = tp + dir * seg;
                    q.z = max(q.z, 4.5f);
                    float rad(float t) {
                        var thin = 5.2f - 2.2f * t;
                        var bushy = tailKind == TailKind.ringed ? max(s.fluff, 2.2f) : s.fluff;
                        return thin + (bushy - 1) * 4.2f * sin(PI * min(1, 0.12f + t * 0.86f)) + (t == 0 ? 0.8f : 0);
                    }
                    Add(tp, rad(t0), q, rad(t1), Part.tail, k: i == 0 ? 7 : 1.5f, up: new V3(-1, 0, 0), t0: t0, t1: t1);
                    tp = q;
                    tailPts.Add((q, rad(t1), t1));
                    var u = (float)(i) / (float)(n - 1); var share = 7 / (float)(n) * (0.55f + 0.9f * u);
                    el += pose.tailCurl * 1.16f * share;
                }
            }
        }

        // Extras
        foreach (var extra in prof.extras) {
            if (portrait && (extra is Extra.hump or Extra.shell or Extra.mane or Extra.ruff)) { continue; }
            switch (extra) {
            case Extra.trunk: {
                // An elephant's trunk: a tapering chain hanging from the muzzle.
                var q = H(13, 0, -6);
                for (int i = 0; i < 4; i++) {
                    var t0 = (float)(i) / 4; var t1 = (float)(i + 1) / 4;
                    var nq = q + new V3(2.5f, 0, -7.5f);
                    Add(q, 5.2f - (float)(i) * 0.8f, nq, 4.4f - (float)(i) * 0.8f, Part.muzzle, k: 3, t0: t0, t1: t1);
                    q = nq;
                }
                break;
            }
            case Extra.tusks: {
                foreach (var side in Sides) {
                    Add(H(10, side * 4.5f, -3.5f), 2.8f, H(19, side * 6.5f, -6.5f), 1.2f, Part.horn, k: 1, up: F);
                }
                break;
            }
            case Extra.hump: {
                Add(V3.Mix(pose.hip, pose.chest, 0.38f) + new V3(0, 0, hr * 0.85f), 12 * s.chub,
                  V3.Mix(pose.hip, pose.chest, 0.52f) + new V3(0, 0, hr * 0.85f), 12 * s.chub, Part.body, k: 5, up: dorsal);
                break;
            }
            case Extra.mane: {
                // A mane runs along the top of the neck, from the withers to the head.
                var c = pose.chest; var h = pose.head;
                for (int i = 0; i < 7; i++) {
                    var t = (float)(i) / 6;
                    var root = V3.Mix(c, h, 0.30f + t * 0.55f);
                    var tip = root + new V3(-3.5f, 0, 7.5f - t * 3.0f);
                    Add(root, 4.2f, tip, 2.2f, Part.acc, k: 2.5f, up: dorsal);
                }
                break;
            }
            case Extra.ruff: {
                // A cheek ruff frames the head on both sides.
                foreach (var side in Sides) {
                    for (int i = 0; i < 3; i++) {
                        var k = (float)(i);
                        var root = V3.Mix(pose.chest, pose.head, 0.38f + k * 0.10f);
                        Add(root, 3.4f, root + new V3(-2.5f + k * 2.0f, side * (8.5f + k * 1.5f), -3.5f), 2.0f, Part.acc, k: 2, up: dorsal);
                    }
                }
                break;
            }
            case Extra.antlers: {
                foreach (var side in Sides) {
                    var rootPoint = H(-2, side * 5.5f, 13);
                    Add(rootPoint, 2.4f, H(-4, side * 8.5f, 24), 1.2f, Part.horn, k: 1, up: F);
                    Add(H(-4, side * 8.5f, 24), 1.2f, H(-9, side * 12.5f, 28), 0.8f, Part.horn, k: 1, up: F);
                    Add(H(-6, side * 6.5f, 20), 1.0f, H(-11, side * 9.5f, 24), 0.7f, Part.horn, k: 1, up: F);
                }
                break;
            }
            case Extra.bigEars: {
                // Already handled by the ear shape, but the veins need a colour.
                break;
            }
            case Extra.shell: {
                // A banded carapace over the torso.
                Add(V3.Mix(pose.hip, pose.chest, 0.15f) + new V3(0, 0, hr * 0.75f), 15 * s.chub,
                  V3.Mix(pose.hip, pose.chest, 0.62f) + new V3(0, 0, hr * 0.75f), 15.5f * s.chub, Part.shell, k: 4, up: dorsal);
                foreach (var side in Sides) {
                    Add(V3.Mix(pose.hip, pose.chest, 0.15f) + new V3(0, side * 8 * s.chub, hr * 0.45f), 10 * s.chub,
                      V3.Mix(pose.hip, pose.chest, 0.62f) + new V3(0, side * 8 * s.chub, hr * 0.45f), 10 * s.chub, Part.shell, k: 3.5f, up: dorsal);
                }
                break;
            }
            case Extra.whiskers: {
                foreach (var side in Sides) {
                    for (int i = 0; i < 2; i++) {
                        Add(H(12, side * (3 + (float)(i) * 2), -5), 0.8f, H(19, side * (7 + (float)(i) * 3), -6), 0.4f, Part.acc, k: 1, up: U);
                    }
                }
                break;
            }
            case Extra.crest: {
                // A plume of feathers on top of the head.
                for (int i = 0; i < 3; i++) {
                    var k = (float)(i) - 1;
                    Add(H(-2 + k * 3, 0, 13), 2.2f, H(-3 + k * 4, k * 1.5f, 24 - abs(k) * 3), 0.8f, Part.plume, k: 1.2f, up: U);
                }
                break;
            }
            case Extra.lure: {
                // A dangling lure on a stalk above the head.
                Add(H(2, 0, 14), 1.6f, H(6, 0, 26), 1.0f, Part.fin, k: 1.2f, up: U);
                Add(H(6, 0, 26), 3.4f, H(6.5f, 0, 29), 3.0f, Part.acc, k: 1.5f, up: U);
                break;
            }
            case Extra.pouches: {
                foreach (var side in Sides) {
                    Add(H(2, side * 5.0f, -8), 5.0f, H(4, side * 6.5f, -15), 4.0f, Part.acc, k: 2.5f, up: U);
                }
                break;
            }
            }
        }
        if (bones && tailPts.Count > 0) {
            tailBones.Add(Flat(pose.hip));
            foreach (var tp in tailPts) tailBones.Add(Flat(tp.p));
        }
        return headR;
    }
}
