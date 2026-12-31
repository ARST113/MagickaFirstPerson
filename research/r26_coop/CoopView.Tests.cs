using System;
using MagickaFirstPerson;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

internal static class CoopViewTests
{
    private static int walks, slides, actions, stops;
    private static float worstDrift;

    private static Vector3 Heading(int degrees)
    {
        double radians = degrees * Math.PI / 180.0;
        return new Vector3((float)Math.Sin(radians), 0f, (float)Math.Cos(radians));
    }

    private static void Near(Vector3 actual, Vector3 expected, float tolerance, string label)
    {
        // A NaN or infinity must also fail the comparison.
        if (!(Vector3.DistanceSquared(actual, expected) <= tolerance * tolerance))
            throw new Exception("CoopView " + label + " expected " + expected + " got " + actual);
    }

    // Character.IGetNetworkUpdate and INetworkUpdate share a single heading
    // for the body and movement. EntityUpdateMessage stores ushort + HalfSingle.
    // The packet angle runs from X toward Z, unlike the FPS camera yaw.
    private static Vector3 Receive(Vector3 facing, Vector3 movement, out Vector3 heading)
    {
        float angle = (float)Math.Atan2(facing.Z, facing.X);
        float unit = MathHelper.WrapAngle(angle) / (2f * (float)Math.PI) + .5f;
        ushort packedAngle = (ushort)(unit * 65535f);
        ushort packedLength = new HalfSingle(movement.Length()).PackedValue;
        angle = (packedAngle / 65535f - .5f) * (2f * (float)Math.PI);
        HalfSingle length = new HalfSingle();
        length.PackedValue = packedLength;
        heading = new Vector3((float)Math.Cos(angle), 0f, (float)Math.Sin(angle));
        return heading * length.ToSingle();
    }

    private static void Walk(Vector3 movement, Vector3 look, Vector3 expected)
    {
        Vector3 facing = CoopPose.Facing(movement, look, true, false);
        Near(facing, expected, .000002f, "travel heading");
        Vector3 decoded;
        Vector3 received = Receive(facing, movement, out decoded);
        Near(decoded, expected, .0001f, "decoded heading");
        // A full angular step is 2*pi/65535. A half-float step below 1 is 1/2048.
        Near(received, movement, .00051f, "received movement");
        worstDrift = Math.Max(worstDrift, Vector3.Distance(received, movement));
        ++walks;
    }

    private static void HoldLook(Vector3 look, Vector3 movement, bool walking, bool aiming)
    {
        Vector3 facing = CoopPose.Facing(movement, look, walking, aiming);
        Near(facing, look, 0f, "reticle");
        Vector3 oldHeading, newHeading;
        Vector3 oldMotion = Receive(look, movement, out oldHeading);
        Vector3 newMotion = Receive(facing, movement, out newHeading);
        Near(newHeading, oldHeading, 0f, "unchanged native orientation");
        Near(newHeading, look, .0001f, "decoded reticle");
        Near(newMotion, oldMotion, 0f, "unchanged native motion");
        if (movement == Vector3.Zero)
        {
            Near(newMotion, Vector3.Zero, 0f, "stationary actor");
            ++stops;
        }
        else ++actions;
    }

    public static int Main()
    {
        int[] forward = { 1, 1, 0,-1,-1,-1, 0, 1 };
        int[] strafe  = { 0, 1, 1, 1, 0,-1,-1,-1 };
        for (int yaw = 0; yaw < 360; ++yaw)
        {
            Vector3 look = Heading(yaw);
            Vector3 right = new Vector3(-look.Z, 0f, look.X);
            for (int i = 0; i < 8; ++i)
            {
                Vector3 move = Vector3.Normalize(forward[i] * look + strafe[i] * right);
                Walk(move, look, Heading(yaw - 45 * i));
                if ((i & 1) == 0) continue;

                // ClampToNavMesh tries the surviving world X or Z component.
                // It does not normalize the shortened movement a second time.
                if (Math.Abs(move.X) > .01f)
                {
                    Walk(Vector3.UnitX * move.X, look, Vector3.UnitX * Math.Sign(move.X));
                    ++slides;
                }
                if (Math.Abs(move.Z) > .01f)
                {
                    Walk(Vector3.UnitZ * move.Z, look, Vector3.UnitZ * Math.Sign(move.Z));
                    ++slides;
                }
            }
            // Stopped or fully blocked, in all combinations of state and aim.
            for (int flags = 0; flags < 4; ++flags)
                HoldLook(look, Vector3.Zero, (flags & 1) != 0, (flags & 2) != 0);

            // Action onset, attack with a residual input, scripted recovery.
            // The input can remain nonzero while native AllowMove is false.
            HoldLook(look, right, true, true);
            HoldLook(look, -look, false, true);
            HoldLook(look, -right, false, false);
            Walk(-look, look, -look);
        }
        Console.WriteLine("PASS CoopView 360 yaws, {0} walks including {1} slides, {2} actions, {3} stops, max drift {4:F7}",
            walks, slides, actions, stops, worstDrift);
        return 0;
    }
}
