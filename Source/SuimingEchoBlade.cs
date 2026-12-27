using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public static partial class BossVfx
    {
        // Shared geometry for short tails of different lengths. The two ends
        // follow the current and previous blade bearings, including on turns.
        static readonly Mesh[] flameArcs = new Mesh[13];
        internal static void EchoFireArc(Vector3 hand, float from, float to, float fade)
        {
            float span = Mathf.DeltaAngle(from, to);
            int steps = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(span) / 10f), 0, 12);
            if (steps == 0) return;
            var arc = flameArcs[steps] ??= TaperedArc(steps * 10f * Mathf.Deg2Rad, .062f);
            float heading = from + span * .5f - 90f;
            hand.y -= .006f;
            MeshAt(arc, hand, Vector3.one * .86f, heading, new Color(1f,.24f,.025f,.82f*fade));
            hand.y += .001f;
            MeshAt(arc, hand, Vector3.one * .90f, heading, new Color(1f,.65f,.13f,.89f*fade));
            hand.y += .001f;
            MeshAt(arc, hand, Vector3.one * .94f, heading, new Color(1f,.94f,.62f,.9f*fade));
        }

        internal static void EchoFireContact(Vector3 point, float yaw, int age)
        {
            point.y = Over + .014f;
            float size = 1f - age / 11f;
            Stamp(Glint, point, .38f * size, yaw + age * 4f, new Color(1f,.43f,.06f));
            point.y += .002f;
            Stamp(Glint, point, .26f * size, yaw + age * 4f, new Color(1f,.97f,.72f));
            for (int i = 0; i < 7; i++)
            {
                float a = yaw + i * 51.43f;
                var pos = point + Rad((90f-a)*Mathf.Deg2Rad, .08f + age * (.045f + i % 3 * .019f));
                MeshAt(Glint, pos, new Vector3(.046f,1,.175f) * size, a,
                    i % 2 == 0 ? new Color(1f,.87f,.37f) : new Color(1f,.45f,.05f));
            }
        }
    }

    public sealed partial class SuimingEcho
    {
        // Purely visual. The echo never equips the caster's actual sword.
        const float BladeLength = 1.16f, GripUV = .126f;
        const int FollowThrough = 9, Recovery = 23;
        static Material blade, tongue, fork;
        int strokeStart = -Recovery;
        float strokeYaw;
        Rot4 strokeFacing;
        Vector3 contact;
        int contactTick = -11;
        float SwingSign => strokeFacing == Rot4.West ? -1f : 1f;

        void ScatterFire(Map map, Vector3 point)
        {
            if (map == null || !map.GetComponent<ElementFlecks>().Admit(ParticleGroup.FireImpact, point, 6, 7, 8))
                return;
            contact = point;
            contactTick = Find.TickManager.TicksGame;
            for (int i = 0; i < 5; i++)
                SuimingFX.ThrowEmber(map, point, strokeYaw + i * 72f, 1.2f + .5f * (i % 3), .28f + .04f * i);
        }

        float StrokeAngle(float age)
        {
            float sweep = Mathf.SmoothStep(0, 1, age / FollowThrough);
            // The far arm is hidden behind the body. Keep its projected
            // sweep on the cuff side instead of lifting it through the head.
            if (strokeFacing == Rot4.North)
                return -133f + (116f + strokeYaw * .29f) * sweep;
            return strokeYaw + SwingSign * (sweep * 114f - 51f);
        }

        void BeginFireStroke(Vector3 target)
        {
            Vector3 delta = target - DrawPos;
            if (delta.x * delta.x + delta.z * delta.z < .001f) return;
            strokeYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            strokeFacing = Rot4.FromAngleFlat(strokeYaw);
            strokeStart = Find.TickManager.TicksGame;
            Rotation = strokeFacing;
            if (appearances[ProjectionIndex] == null) CaptureProjection();
        }

        // Anchor the painted grip at the cuff. Moving and turning the blade must
        // never move the grip by half a sprite, even when looking away.
        void BladePose(Vector3 root, int now, out Vector3 hand, out float yaw)
        {
            bool side = Rotation.IsHorizontal;
            float sign = Rotation == Rot4.West || Rotation == Rot4.North ? -1f : 1f;
            float beat = (now + thingIDNumber * 11 % 60) * .114f;
            hand = root + new Vector3(sign * (side ? .123f : .204f), 0,
                (side ? -.085f : -.112f) + .012f * Mathf.Sin(beat));
            hand.y += Rotation == Rot4.North ? -.015f : .036f;
            float ready = (side ? 62f : Rotation == Rot4.North ? 156f : 132f) + Mathf.Sin(beat - .6f) * 3.5f;
            yaw = sign * ready;
            int age = now - strokeStart;
            if (age < 0 || age >= Recovery || Rotation != strokeFacing) return;
            float swing = Mathf.SmoothStep(0, 1, age / (float)FollowThrough);
            float settle = Mathf.SmoothStep(0, 1, (age - FollowThrough) / (float)(Recovery - FollowThrough));
            float reach = Mathf.Sin(swing * Mathf.PI);
            hand += Direction(strokeYaw) * (.082f * reach);
            // Sweep through the contact bearing, then ease back to the guard.
            yaw = Mathf.LerpAngle(StrokeAngle(age), yaw, settle);
        }

        static Vector3 Direction(float angle)
        {
            float rad = angle * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0, Mathf.Cos(rad));
        }

        void TickFireBlade(int now)
        {
            int age = now - strokeStart;
            bool sweeping = age >= 0 && age <= FollowThrough && Rotation == strokeFacing;
            if (!sweeping && (now + thingIDNumber) % 7 != 0) return;
            BladePose(DrawPos, now, out var hand, out float angle);
            float wave = Mathf.Sin(now * 2.39f + thingIDNumber % 37);
            var point = hand + Direction(angle) * (sweeping ? .78f + wave * .11f : .58f + wave * .24f);
            // Leave detached flecks in world space. The shared map budget also
            // suppresses duplicate sparks when several echoes strike together.
            float tangent = angle + SwingSign * 90f;
            SuimingFX.Ember(Map, point, sweeping ? tangent + wave * 14f : wave * 22f,
                sweeping ? 2.4f : .68f, sweeping ? .29f : .18f + wave * .04f);
        }

        void DrawFireBlade(Vector3 root)
        {
            if (blade == null)
            {
                const string path = "Yunjianzi/Suiming/";
                blade = MaterialPool.MatFrom(path + "EchoBlade", ShaderDatabase.TransparentPostLight);
                tongue = MaterialPool.MatFrom(path + "EmberWillow", ShaderDatabase.TransparentPostLight);
                fork = MaterialPool.MatFrom(path + "EmberFork", ShaderDatabase.TransparentPostLight);
            }
            int now = Find.TickManager.TicksGame;
            if (now >= contactTick && now - contactTick < 11)
                BossVfx.EchoFireContact(contact, strokeYaw, now - contactTick);
            BladePose(root, now, out var hand, out float yaw);
            var axis = Direction(yaw);
            int age = now - strokeStart;
            if (age > 0 && age <= FollowThrough + 5 && Rotation == strokeFacing)
            {
                BossVfx.EchoFireArc(hand, StrokeAngle(age - 5), StrokeAngle(age),
                    Mathf.Clamp01((FollowThrough + 5 - age) / 5f));
                for (int i = 1; i <= 5; i++)
                {
                    float past = age - i;
                    if (past < 0 || past > FollowThrough) continue;
                    float a = StrokeAngle(past);
                    float fade = 1f - i / 6f;
                    var pos = hand + Direction(a) * (.825f + .066f * Mathf.Sin(i * 2.4f));
                    pos.y -= .004f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos,
                        Quaternion.AngleAxis(a - SwingSign * 54f, Vector3.up),
                        new Vector3(.27f * fade, 1f, .42f * fade)), i % 3 == 0 ? fork : tongue, 0);
                }
            }
            var center = hand + axis * ((.5f - GripUV) * BladeLength);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center,
                Quaternion.AngleAxis(yaw, Vector3.up),
                new Vector3(.51f, 1f, BladeLength)), blade, 0);
            // Two offset tongues grow and lift away, even while standing still.
            for (int i = 0; i < 2; i++)
            {
                float u = ((now + thingIDNumber % 17 + i * 9) % 19) / 19f;
                float size = Mathf.Sin(u * Mathf.PI) * (i == 0 ? .19f : .146f);
                var p = hand + axis * (.26f + .34f * i + .16f * u);
                p.z += .028f + .09f * u * u;
                p.y -= .002f;
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(p,
                    Quaternion.AngleAxis(14f * Mathf.Sin(u * 6.28f + i), Vector3.up),
                    new Vector3(size * .75f, 1, size * 1.32f)), i == 0 ? fork : tongue, 0);
            }
        }
    }
}
