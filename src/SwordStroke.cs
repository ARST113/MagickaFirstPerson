using System;
using Microsoft.Xna.Framework;

namespace FirstPersonMod.Research.Hands
{
    internal enum SwordCut { Forehand, Return, Chop, Thrust }

    // Camera space, with -Z in front of the player. Grip is the centre of
    // the palm, Blade the shaft, Roll the angle of the edge about the shaft.
    internal struct SwordStroke
    {
        internal Vector3 Grip, Blade;
        internal float Reach, Roll;
        private static readonly SwordStroke Ready =
            new SwordStroke(.71f,-.49f,-.98f, -.15f,.97f,-.23f, 1.10f,0f);

        private SwordStroke(float x, float y, float z, float bx, float by,
            float bz, float roll, float reach)
        {
            Grip = new Vector3(x,y,z);
            Blade = Vector3.Normalize(new Vector3(bx,by,bz));
            Roll = roll;
            Reach = reach;
        }

        internal static SwordCut Select(int direction, bool alternate)
        {
            if (direction == -2) return SwordCut.Thrust;
            if (direction == 2) return SwordCut.Chop;
            if (direction != 0) return direction < 0 ? SwordCut.Forehand : SwordCut.Return;
            return alternate ? SwordCut.Return : SwordCut.Forehand;
        }

        private static float Ease(float t)
        {
            t = MathHelper.Clamp(t,0,1);
            return t*t*(3f-2f*t);
        }

        // Shortest rotation between unit vectors (neither arm nor sword
        // samples the antipode). The edge has its own authored twist.
        private static Matrix Turn(Vector3 from, Vector3 to)
        {
            Vector3 axis = Vector3.Cross(from, to);
            Quaternion q = new Quaternion(axis, 1f + Vector3.Dot(from,to));
            if (q.LengthSquared() < .000001f) return Matrix.Identity;
            q.Normalize();
            return Matrix.CreateFromQuaternion(q);
        }

        internal Matrix Transform(Matrix sway, Vector3 offset)
        {
            Matrix weapon = Matrix.CreateRotationY(Roll) * Turn(Vector3.Up,Blade) * sway;
            weapon.Translation = Grip + offset;
            return weapon;
        }

        // In the native wizard, RightAttach.X runs through the knuckles,
        // RightAttach.Z points back into the wrist. The item uses +Y for
        // its long axis and Z for the crossguard. Do this conversion once.
        internal static Matrix GripSpace(Vector3 grip, Vector3 wrist, Vector3 shaft)
        {
            Vector3 side = Vector3.Cross(shaft,wrist-grip);
            if (side.LengthSquared()<.000001f) return Matrix.CreateTranslation(-grip);
            Matrix socket = Matrix.Identity;
            socket.Up = Vector3.Normalize(shaft);
            socket.Right = Vector3.Normalize(side);
            socket.Backward = Vector3.Cross(socket.Right,socket.Up);
            socket.Translation = grip;
            return Matrix.Invert(socket);
        }

        internal static Matrix Forearm(Matrix hand, Vector3 socket, Vector3 wrist, Vector3 shoulder,
            float projectionY, float reach)
        {
            // The hilt can turn freely in front of the cuff. Bend at the
            // actual wrist and send the loose end towards the right elbow.
            Vector3 pivot = Vector3.Transform(wrist,hand);
            Vector3 arm = shoulder-wrist;
            if (arm.LengthSquared()<.00001f) return hand;
            float side = shoulder.X < 0f ? -1f : 1f;
            Vector3 elbow = new Vector3(side*(.94f+.13f*reach),-.98f,-.19f);
            Vector3 aim = Vector3.Normalize(elbow-pivot);
            Vector3 heel = Vector3.TransformNormal(wrist-socket,hand);
            if (heel.LengthSquared()>.00001f)
            {
                // A sleeve pointing back over the palm hides the hilt. Keep
                // a positive bend towards the heel even for the low return.
                heel.Normalize();
                float tilt = Vector3.Dot(aim,heel);
                aim += heel*Math.Max(.0f,.52f-tilt);
                aim.Normalize();
            }
            Matrix sleeve = Turn(Vector3.Normalize(arm), aim);
            sleeve.Translation = pivot - Vector3.TransformNormal(wrist,sleeve);
            return FitSleeve(sleeve,wrist,shoulder,projectionY,1f);
        }

        // The extracted sleeve stops short of the shoulder. Keep that open
        // edge below the camera frustum, even at full extension. Only the
        // fabric uses this transform. The hand and weapon stay rigid.
        internal static Matrix FitSleeve(Matrix view, Vector3 wrist, Vector3 shoulder,
            float projectionY, float reach)
        {
            if (reach <= 0f || projectionY < .01f) return view;
            Vector3 end = Vector3.Transform(shoulder,view);
            float gap = end.Y - end.Z / projectionY + .38f;
            if (gap <= 0f) return view;
            Vector3 pivot = Vector3.Transform(wrist,view);
            Vector3 d = end - pivot;
            float length2 = d.LengthSquared();
            float drop = d.Z / projectionY - d.Y;
            if (length2 < .001f || drop < .08f) return view;
            float k = Math.Min(1.95f,gap / drop) * Ease(reach * 8f) / length2;
            // Stretch only along the forearm, leaving the cuff width alone.
            Matrix fit = Matrix.Identity;
            fit.M11 += k*d.X*d.X;
            fit.M22 += k*d.Y*d.Y;
            fit.M33 += k*d.Z*d.Z;
            fit.M12 = fit.M21 = k*d.X*d.Y;
            fit.M23 = fit.M32 = k*d.Y*d.Z;
            fit.M13 = fit.M31 = k*d.X*d.Z;
            fit.Translation = pivot - Vector3.TransformNormal(pivot,fit);
            return view * fit;
        }

        // Cubic Bezier in pose space. Both attack segments use matching
        // tangents through contact instead of stopping on the target.
        private static SwordStroke Curve(SwordStroke a, SwordStroke b,
            SwordStroke c, SwordStroke d, float t)
        {
            float s=1f-t, k0=s*s*s, k1=3f*s*s*t, k2=3f*s*t*t, k3=t*t*t;
            SwordStroke p;
            p.Grip = a.Grip*k0 + b.Grip*k1 + c.Grip*k2 + d.Grip*k3;
            p.Blade = Vector3.Normalize(a.Blade*k0 + b.Blade*k1 + c.Blade*k2 + d.Blade*k3);
            p.Roll = a.Roll*k0 + b.Roll*k1 + c.Roll*k2 + d.Roll*k3;
            p.Reach = a.Reach*k0 + b.Reach*k1 + c.Reach*k2 + d.Reach*k3;
            return p;
        }

        internal static SwordStroke Recover(SwordStroke hit, SwordStroke ready, float time)
        {
            return Curve(hit,hit,ready,ready,MathHelper.Clamp(time,0f,1f));
        }

        // The sword's spell marker, rather than a damage window, is the
        // contact here. Lift beside the head, sweep through the sight and
        // recover low on the right so the spell stays visible.
        internal static SwordStroke Discharge(SwordStroke guard, float time, float contact)
        {
            if (!(time > 0f && time < 1f)) return guard;
            float lift = contact*.54f;
            SwordStroke high = new SwordStroke(.67f,.073f,-.964f, .083f,.984f,.053f, .88f,.34f);
            if (time < lift) return Curve(guard,guard,high,high,time/lift);

            // The hilt and wrist lead the tip. At release, a point 0.76
            // units along the edge lies exactly on the centre ray.
            SwordStroke hit = new SwordStroke(.202f,-.275f,-1.285f, -.266f,.362f,-.894f, 2.13f,.96f);
            SwordStroke lead = new SwordStroke(.445f,-.036f,-1.14f, -.06f,.89f,-.46f, 1.49f,.81f);
            float swing = contact-lift;
            if (time < contact) return Curve(high,high,lead,hit,(time-lift)/swing);

            // Continue the grip and the angular velocity through the marker.
            float brake = Math.Min(.137f,swing*.84f);
            SwordStroke low = new SwordStroke(.013f,-.564f,-1.17f, -.52f,-.53f,-.67f, 2.95f,.84f);
            if (time < contact+brake)
            {
                float k = brake/swing;
                SwordStroke through = hit;
                through.Grip += (hit.Grip-lead.Grip)*k;
                through.Blade += (hit.Blade-lead.Blade)*k;
                through.Roll += (hit.Roll-lead.Roll)*k;
                through.Reach += (hit.Reach-lead.Reach)*k;
                return Curve(hit,through,low,low,(time-contact)/brake);
            }
            float settle = Math.Min(.285f,1f-contact-brake);
            SwordStroke tuck = new SwordStroke(.75f,-.473f,-.985f, .43f,.12f,-.89f, 1.35f,.2f);
            return Curve(low,low,tuck,guard,Ease((time-contact-brake)/settle));
        }

        // weapon_warhammer only. The flat face on the local -Z side
        // leads this compact overhand blow.
        internal static SwordStroke Hammer(float time, float contact)
        {
            if (!(time > 0f && time < 1f)) return Ready;
            contact = MathHelper.Clamp(contact,.15f,.72f);
            float lift = contact*.36f, release = contact*.57f;
            float brake = contact + Math.Min(.18f,(1f-contact)*.39f);
            SwordStroke high = new SwordStroke(.815f,-.35f,-1.157f, .044f,.973f,-.245f, .92f,.27f);
            if (time < lift) return Curve(Ready,Ready,high,high,time/lift);
            if (time < release) return high;
            // Measured from the four striking corners in warhammer_0,
            // after attach0 alignment and 1.02 * 1.14 scale. The centre
            // (-.00081,.96841,-.32820) crosses the reticle at DealDamage.
            SwordStroke hit = new SwordStroke(.35790f,-.62014f,-1.317f, -.17f,.82f,-.547f, .69f,.94f);
            if (time < contact)
            {
                SwordStroke lead = new SwordStroke(.49f,-.515f,-1.196f, -.087f,.89f,-.445f, .71f,.72f);
                return Curve(high,high,lead,hit,(time-release)/(contact-release));
            }
            SwordStroke low = new SwordStroke(.224f,-.797f,-1.32f, -.33f,.63f,-.69f, .75f,.86f);
            if (time < brake)
            {
                SwordStroke follow = new SwordStroke(.272f,-.69f,-1.396f, -.225f,.77f,-.614f, .68f,1f);
                return Curve(hit,follow,low,low,(time-contact)/(brake-contact));
            }
            // Let the head lag behind the returning elbow, then lift on
            // the right. Keep the handle on the same side of the wrist.
            SwordStroke trail = new SwordStroke(.43f,-.835f,-1.20f, -.28f,.61f,-.734f, .79f,.58f);
            SwordStroke rise = new SwordStroke(.82f,-.693f,-1.045f, .19f,.73f,-.657f, .98f,.15f);
            return Curve(low,trail,rise,Ready,Ease((time-brake)/(1f-brake)));
        }

        // Excalibur keeps its stone. Set the whole rigid grip farther away,
        // keeping the hand in the same part of the frame as the FOV changes.
        internal static SwordStroke Excalibur(float time, float contact, SwordCut cut, float fov)
        {
            float depth = MathHelper.Clamp(.726543f / (float)Math.Tan(fov*.5f), .86f, 1.21f);
            SwordStroke ready = new SwordStroke(.669f,-.625f,-1.25f*depth, .100f,.855f,-.518f, .63f,0f);
            if (!(time > 0f && time < 1f)) return ready;
            contact = MathHelper.Clamp(contact,.15f,.72f);
            // Keep a long wind-up on the stock clip without snapping on short clips.
            float lift = contact - Math.Min(.163f, contact*.47f);
            float brake = Math.Min((1f-contact)*.39f,(contact-lift)*.72f);
            float side = cut == SwordCut.Forehand ? 1f : cut == SwordCut.Return ? -1f : 0f;
            float dip = cut == SwordCut.Thrust ? .12f : 0f;
            SwordStroke high = new SwordStroke(.701f+.023f*side,-.499f-dip,-1.34f*depth,
                -.003f+.060f*side,.917f,-.397f-dip, .41f+.045f*side,.26f);
            if (time < lift) return Curve(ready,ready,high,high,time/lift);

            // The centre of the 102 stone vertices' bounds after attach0
            // alignment and the stock 1.02 * 1.14 scale crosses the sight.
            SwordStroke hit = new SwordStroke(.383986f,-.697289f,-1.3f*depth,
                -.44f,.60f,-.67f, .13f,.89f);
            SwordStroke lead = new SwordStroke(.54f,-.475f-.8f*dip,-1.405f*depth,
                -.293f+.06f*side,.804f,-.518f-dip, .226f+.018f*side,.69f);
            if (time < contact) return Curve(high,high,lead,hit,(time-lift)/(contact-lift));
            SwordStroke low = new SwordStroke(.202f,-.804f,-1.33f*depth,
                -.53f-.040f*side,.278f,-.805f, -.085f,.93f);
            if (time < contact+brake)
            {
                // Carry the same velocity through impact before braking.
                float k = brake/(contact-lift);
                SwordStroke through = hit;
                through.Grip += (hit.Grip-lead.Grip)*k;
                through.Blade += (hit.Blade-lead.Blade)*k;
                through.Roll += (hit.Roll-lead.Roll)*k;
                through.Reach += (hit.Reach-lead.Reach)*k;
                return Curve(hit,through,low,low,(time-contact)/brake);
            }
            // Recover from below and outside the sight, elbow first.
            SwordStroke trail = new SwordStroke(.59f,-.88f,-1.31f*depth, -.145f,.149f,-.955f, -.03f,.58f);
            SwordStroke rise = new SwordStroke(.681f,-.79f,-1.24f*depth, .12f,.35f,-.922f, .369f,.17f);
            return Curve(low,trail,rise,ready,Ease((time-contact-brake)/(1f-contact-brake)));
        }

        // Gungnir points forward even between attacks. Keep its long tail
        // clear of the eye and drive the point along the shaft.
        internal static SwordStroke Gungnir(float time, float contact)
        {
            SwordStroke guard = new SwordStroke(.69f,-.47f,-1.03f, -.03f,.442f,-.895f, 1.54f,0f);
            if (!(time > 0f && time < 1f)) return guard;
            contact = MathHelper.Clamp(contact,.15f,.72f);
            float launch = contact*.32f;
            SwordStroke draw = new SwordStroke(.757f,-.474f,-.93f, -.126f,.275f,-.953f, 1.64f,0f);
            if (time < launch) return Curve(guard,guard,draw,draw,time/launch);

            // gungnr_0's actual point after the half-turn and 1.02 * 1.14
            // scale is (-.00018,1.87902,.00035). It meets the sight at z=-3.35.
            SwordStroke hit = new SwordStroke(.40965f,-.44932f,-1.57208f, -.22f,.241f,-.954f, 1.76f,.86f);
            float push = contact-launch;
            if (time < contact)
            {
                SwordStroke lead = hit;
                lead.Grip -= hit.Blade*.24f;
                lead.Reach = .67f;
                return Curve(draw,draw,lead,hit,(time-launch)/push);
            }
            float brake = Math.Min(push*.48f,(1f-contact)*.32f);
            SwordStroke full = hit;
            full.Grip += hit.Blade*.169f;
            full.Reach = 1f;
            if (time < contact+brake)
            {
                SwordStroke through = hit;
                through.Grip += hit.Blade*(.24f*brake/push);
                through.Reach += .19f*brake/push;
                return Curve(hit,through,full,full,(time-contact)/brake);
            }
            float back = (time-contact-brake)/(1f-contact-brake);
            SwordStroke low = new SwordStroke(.707f,-.511f,-.995f, -.135f,.26f,-.956f, 1.75f,.06f);
            if (back < .58f) return Curve(full,full,low,low,back/.58f);
            return Curve(low,low,guard,guard,(back-.58f)/.42f);
        }

        internal static SwordStroke Sample(float time, float contact)
        {
            return Sample(time,contact,SwordCut.Forehand);
        }

        // Keep the palm fixed and tip the long ice blade forward. Only the
        // starting/return key changes, with the original contact and follow-up.
        internal static SwordStroke Chill(float time, float contact, SwordCut cut, float fov)
        {
            return LongBlade(time, contact, cut, fov, 6f, 18f);
        }

        internal static SwordStroke LongBlade(float time, float contact, SwordCut cut,
            float fov, float degreesAt72, float limit)
        {
            SwordStroke guard = Ready;
            float tilt = MathHelper.Clamp(MathHelper.ToRadians(degreesAt72) +
                (degreesAt72 == 0f ? .95f : .65f) * (MathHelper.ToRadians(72f) - fov),
                0f, MathHelper.ToRadians(limit));
            if (tilt <= 0f) return Sample(time, contact, cut);
            guard.Blade = Vector3.TransformNormal(guard.Blade, Matrix.CreateRotationX(-tilt));
            return Sample(time, contact, cut, guard);
        }

        internal static SwordStroke Sample(float time, float contact, SwordCut cut)
        {
            return Sample(time, contact, cut, Ready);
        }

        private static SwordStroke Sample(float time, float contact, SwordCut cut, SwordStroke guard)
        {
            if (time <= 0f || time >= 1f) return guard;
            contact = MathHelper.Clamp(contact,.15f,.72f);
            float wind = contact - Math.Min(.19f,contact*.62f);
            if (cut == SwordCut.Return) wind = Math.Max(wind, contact*.59f);
            float finish = contact + Math.Min(.22f,(1f-contact)*.43f);
            SwordStroke load, lead, hit, exit, stop, recover;
            switch (cut)
            {
                case SwordCut.Return:
                    // Low backhand. The tip first drops below the target.
                    load = new SwordStroke(.01f,-.58f,-.93f, -.94f,-.23f,-.28f, -1.00f,.32f);
                    lead = new SwordStroke(.13f,-.49f,-1.03f, -.92f,.12f,-.34f, -1.05f,.72f);
                    hit = new SwordStroke(.35f,-.33f,-1.14f, -.46f,.434f,-.776f, -0.68f,.93f);
                    exit = new SwordStroke(.59f,-.16f,-1.23f, .16f,.66f,-.74f, 0.47f,1f);
                    stop = new SwordStroke(.94f,-.17f,-1.01f, .91f,.38f,-.24f, 0.88f,.74f);
                    recover = new SwordStroke(.78f,-.62f,-.82f, .33f,.92f,-.23f, 0.49f,.15f);
                    break;
                case SwordCut.Chop:
                    load = new SwordStroke(.59f,.16f,-.82f, .12f,.97f,.21f, 0.49f,.29f);
                    lead = new SwordStroke(.39f,-.05f,-1.04f, -.11f,.86f,-.5f, 1.18f,.77f);
                    hit = new SwordStroke(.202f,-.275f,-1.17f, -.266f,.362f,-.894f, 2.13f,.96f);
                    exit = new SwordStroke(.09f,-.53f,-1.26f, -.4f,-.34f,-.85f, 2.91f,1f);
                    stop = new SwordStroke(.14f,-.68f,-1.13f, -.44f,-.57f,-.7f, 3.20f,.87f);
                    recover = new SwordStroke(.72f,-.56f,-.89f, .41f,.09f,-.92f, 1.33f,.13f);
                    break;
                case SwordCut.Thrust:
                    load = new SwordStroke(.65f,-.56f,-.78f, -.3f,.11f,-.96f, 2.65f,.24f);
                    lead = new SwordStroke(.31f,-.29f,-1.02f, -.35f,.2f,-.92f, 2.57f,.7f);
                    hit = new SwordStroke(.176f,-.161f,-1.44f, -.19f,.174f,-.965f, 2.43f,.95f);
                    exit = new SwordStroke(.135f,-.127f,-1.59f, -.15f,.14f,-.98f, 2.38f,1f);
                    stop = new SwordStroke(.196f,-.231f,-1.43f, -.24f,.1f,-.97f, 2.45f,.85f);
                    recover = new SwordStroke(.8f,-.59f,-.75f, -.12f,.29f,-.96f, 1.66f,.15f);
                    break;
                default:
                    // The hand starts above and to the right. The edge
                    // sweeps across the sight, then falls away to the left.
                    load = new SwordStroke(.95f,-.12f,-.84f, .72f,.67f,-.08f, 0.05f,.28f);
                    lead = new SwordStroke(.65f,-.079f,-1.04f, .04f,.77f,-.64f, -0.12f,.71f);
                    hit = new SwordStroke(.394f,-.227f,-1.17f, -.519f,.299f,-.8f, -1.69f,.92f);
                    exit = new SwordStroke(.077f,-.39f,-1.29f, -.97f,-.12f,-.27f, -1.42f,1f);
                    stop = new SwordStroke(-.24f,-.55f,-1.04f, -.92f,-.36f,-.19f, -1.04f,.89f);
                    recover = new SwordStroke(.59f,-.77f,-.82f, .39f,-.18f,-.91f, 1.20f,.19f);
                    break;
            }
            if (time < wind)
            {
                if (cut == SwordCut.Return)
                {
                    // Draw across the belt, below the line of sight.
                    SwordStroke belt = new SwordStroke(.53f,-.79f,-.92f, .08f,.1f,-.96f, -0.15f,.17f);
                    return Curve(guard,belt,belt,load,Ease(time/wind));
                }
                return Curve(guard,guard,load,load,time/wind);
            }
            if (time < contact) return Curve(load,load,lead,hit,(time-wind)/(contact-wind));
            if (time < finish) return Curve(hit,exit,stop,stop,(time-contact)/(finish-contact));
            // Settle without retracing the cutting edge across the sight.
            float t = (time-finish)/(1f-finish);
            return Curve(stop,stop,recover,guard,Ease(t));
        }
    }
}
