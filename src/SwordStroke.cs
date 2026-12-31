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

        // The sword's spell marker is the contact for a discharge.
        internal static SwordStroke Discharge(SwordStroke guard, float time, float contact)
        {
            if (!(time > 0f && time < 1f)) return guard;
            return EdgeArc(guard,time,contact,Wind(contact,SwordCut.Chop),SwordCut.Chop);
        }

        internal static float Release(float contact)
        {
            return contact + Math.Min(.205f,(1f-contact)*.48f);
        }

        // Stop the complete transform at the hit. A separate low pose used
        // to rotate the tip below the hilt and then point it into the camera.
        private static SwordStroke FromContact(SwordStroke hit, SwordStroke guard, float t, float contact)
        {
            float release = Release(contact);
            if (t <= release) return hit;
            float u = (t-release)/Math.Min(.34f,1f-release);
            if (u >= 1f) return guard;
            return Curve(hit,hit,guard,guard,u);
        }

        internal static float Sway(float time,float contact)
        {
            if (!(time > 0f && time < 1f)) return 1f;
            if (time < contact) return 1f-Ease(time/(contact*.35f));
            float release = Release(contact);
            return Ease((time-release)/Math.Min(.34f,1f-release));
        }

        // Restrict the grounding gesture to swords. Many other objects share
        // Slash/Thrust, including bottles, frying pans, claws and spears.
        internal static bool CanPlant(string name)
        {
            switch (name)
            {
                case "weapon_blunt_blade": case "weapon_broken_sword":
                case "weapon_sharp_blade": case "weapon_barbarian_sword":
                case "weapon_blade_of_chill": case "weapon_blade_of_surt":
                case "weapon_ch_cursed_sword": case "weapon_dothrake_blade":
                case "weapon_dungeons_barbsword": case "weapon_elf_slasher":
                case "weapon_epic_sword_of_destruction": case "weapon_exotic_blade":
                case "weapon_exotic_blade_2": case "weapon_founders_sabre":
                case "weapon_frostjoy": case "weapon_gladius": case "weapon_gloryblade":
                case "weapon_gram": case "weapon_grayskull": case "weapon_heirloom_ornate_war_sabre":
                case "weapon_holy_divider": case "weapon_horsebane": case "weapon_light_saber":
                case "weapon_masamune": case "weapon_mastersword": case "weapon_morgul_blade":
                case "weapon_mortus": case "weapon_mulmat_al_efir": case "weapon_obsidian_tear":
                case "weapon_quietus": case "weapon_sharpe": case "weapon_sinister":
                case "weapon_stormbringer": case "weapon_stung": case "weapon_thunderblade":
                case "weapon_tyrfing": case "weapon_votal_sword": case "weapon_wight_blade":
                case "weapon_zsaber": case "weapon_alucarts_rapier": return true;
                default: return false;
            }
        }

        internal static SwordStroke Plant(SwordStroke guard, float progress, bool shortBlade)
        {
            // Pivot through a forward-facing pose so the grip never passes
            // through the antipode. Then drive the whole hilt straight down.
            if (progress <= 0f) return guard;
            SwordStroke high = new SwordStroke(.47f,.343f,-1.256f, -.34f,-.849f,-.405f, 2.77f,.60f);
            if (progress < .62f)
            {
                SwordStroke over = new SwordStroke(.762f,.183f,-1.012f, -.36f,.04f,-.93f, 1.99f,.42f);
                return Curve(guard,over,high,high,Ease(progress/.62f));
            }
            SwordStroke planted = high;
            planted.Grip = shortBlade ? new Vector3(.308f,-.334f,-1.145f) :
                new Vector3(.406f,-.075f,-1.397f);
            planted.Reach = .90f;
            return Curve(high,high,planted,planted,MathHelper.Clamp((progress-.62f)/.38f,0f,1f));
        }

        internal static SwordStroke Unplant(SwordStroke planted, SwordStroke guard, float time)
        {
            SwordStroke withdraw = new SwordStroke(.66f,.112f,-1.23f, -.41f,-.18f,-.89f, 2.13f,.453f);
            return Curve(planted,withdraw,guard,guard,Ease(time));
        }

        // Project the two native Crush_Medium clips into the space visible
        // in front of the eye. Both wind up over the right shoulder, the
        // second deeper. Phases use the clip clock, including the low hold.
        internal static SwordStroke Hammer(float time, bool second)
        {
            float t = MathHelper.Clamp(time,0f,1f);
            SwordStroke start = new SwordStroke(.825f,-.265f,-1.13f, .22f,.957f,.15f, .81f,.25f);
            SwordStroke wind = second
                ? new SwordStroke(.91f,-.167f,-.996f, .114f,.926f,.36f, .64f,.35f)
                : new SwordStroke(.83f,-.093f,-1.05f, .267f,.94f,.205f, .76f,.34f);
            if (t < .30f) return Recover(start,wind,t/.30f);
            SwordStroke overhead = new SwordStroke(.74f,-.084f,-1.18f, .085f,.995f,-.044f, .55f,.46f);
            if (t < .41f) return Recover(wind,overhead,(t-.30f)/.11f);

            // Screen contact at chest height is near .535, inside the
            // original .28-.60 damage window. The flat face leads the drop.
            float contact = second ? .5335f : .535f;
            SwordStroke hit = new SwordStroke(.265f,-.266f,-1.37f, -.20f,.56f,-.81f, .33f,.94f);
            SwordStroke lead = new SwordStroke(.455f,-.095f,-1.365f, -.14f,.963f,-.205f, .395f,.86f);
            if (t < contact)
                return Curve(overhead,overhead,lead,hit,(t-.41f)/(contact-.41f));
            SwordStroke low = new SwordStroke(.21f,second ? -.525f : -.47f,-1.345f,
                -.155f,second ? -.29f : -.245f,-.96f, .30f,1f);
            if (t < .615f)
            {
                float k = (.615f-contact)/(contact-.41f);
                SwordStroke through = hit;
                through.Grip += (hit.Grip-lead.Grip)*k;
                through.Blade += (hit.Blade-lead.Blade)*k;
                through.Roll += (hit.Roll-lead.Roll)*k;
                through.Reach += (hit.Reach-lead.Reach)*k;
                return Curve(hit,through,low,low,(t-contact)/(.615f-contact));
            }
            SwordStroke settle = new SwordStroke(.254f,-.454f,-1.365f, -.13f,-.165f,-.978f, .32f,.92f);
            return Recover(low,settle,(t-.615f)/.385f);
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

        internal static float Wind(float contact, SwordCut cut)
        {
            if (cut == SwordCut.Thrust) return contact - Math.Min(.19f,contact*.62f);
            return contact - Math.Min(.26f, contact*(cut==SwordCut.Return ? .49f : .63f));
        }

        // The stock sword's bevels and crossguard run along local Z. Keep
        // local X (the broad-face normal) constant over the entire cut.
        // The hand follows a semicircle in that same plane. Therefore
        // neither the wrist velocity nor the edge velocity hits flat-first.
        private static SwordStroke EdgeArc(SwordStroke guard, float time, float contact,
            float wind, SwordCut cut)
        {
            bool back = cut == SwordCut.Return;
            bool chop = cut == SwordCut.Chop;
            Vector3 point = new Vector3(.16678f,-.24041f,-1.285f);
            Vector3 through = Vector3.Normalize(new Vector3(-.21945f,.31633f,-.92292f));
            Vector3 lift = back ? new Vector3(-.905f,.425f,0f) :
                chop ? new Vector3(.53f,.848f,0f) : new Vector3(.916f,.401f,0f);
            lift = Vector3.Normalize(lift-through*Vector3.Dot(lift,through));
            float phase = MathHelper.Clamp((time-wind)/(contact-wind),0f,1f);
            float theta = MathHelper.Pi*phase;
            float remaining = .5f+.5f*(float)Math.Cos(theta);
            float arc = time<=wind || time>=contact ? 0f : (float)Math.Sin(theta);
            float pitch = (1f-phase)*(back ? 1.10f : chop ? 1.09f : 1.36f);
            float c = (float)Math.Cos(pitch), s = (float)Math.Sin(pitch);

            SwordStroke pose;
            Vector3 chord = lift*(back ? .755f : chop ? .407f : .735f) + through*(back ? .105f : .125f);
            Vector3 radius = .5f*Vector3.Cross(Vector3.Cross(through,lift),chord);
            pose.Grip = point + chord*remaining + radius*arc;
            pose.Blade = through*c + lift*s;
            Vector3 edge = (lift*c-through*s)*(back ? -1f : 1f);
            // Express the transported edge in the grip's reference frame.
            Vector3 local = Vector3.TransformNormal(edge,Turn(pose.Blade,Vector3.Up));
            pose.Roll = (float)Math.Atan2(local.X,local.Z);
            pose.Reach = .96f-.61f*remaining;
            if (time < wind) return Curve(guard,guard,pose,pose,time/wind);
            if (time < contact) return pose;
            return FromContact(pose,guard,time,contact);
        }

        private static SwordStroke Sample(float time, float contact, SwordCut cut, SwordStroke guard)
        {
            if (time <= 0f || time >= 1f) return guard;
            contact = MathHelper.Clamp(contact,.15f,.72f);
            float wind = Wind(contact,cut);
            if (cut != SwordCut.Thrust)
                return EdgeArc(guard,time,contact,wind,cut);
            SwordStroke load = new SwordStroke(.65f,-.45f,-.94f, -.17f,.12f,-.98f, 2.34f,.24f);
            SwordStroke lead = new SwordStroke(.31f,-.29f,-1.02f, -.22f,.19f,-.97f, 2.57f,.7f);
            SwordStroke hit = new SwordStroke(.176f,-.161f,-1.44f, -.19f,.174f,-.965f, 2.43f,.95f);
            if (time < wind) return Curve(guard,guard,load,load,time/wind);
            if (time < contact) return Curve(load,load,lead,hit,(time-wind)/(contact-wind));
            // Thrust travels along its own axis and has no diagonal edge.
            float finish = contact + Math.Min(.22f,(1f-contact)*.43f);
            SwordStroke exit = new SwordStroke(.135f,-.127f,-1.59f, -.24f,.21f,-.97f, 2.38f,1f);
            SwordStroke stop = new SwordStroke(.196f,-.31f,-1.43f, -.36f,-.105f,-.94f, 2.45f,.85f);
            SwordStroke recover = new SwordStroke(.8f,-.47f,-1.01f, .28f,-.47f,-.87f, 2.02f,.15f);
            if (time < finish) return Curve(hit,exit,stop,stop,(time-contact)/(finish-contact));
            float t = (time-finish)/(1f-finish);
            return Curve(stop,stop,recover,guard,Ease(t));
        }
    }
}
