using System;
using FirstPersonMod.Research.Hands;
using Microsoft.Xna.Framework;

internal static class NativeFirstPersonAnimationTests
{
    private static int count;

    private static void Require(bool ok, string explanation)
    {
        count++;
        if (!ok) throw new Exception("FAIL " + count + ": " + explanation);
    }

    private static bool Near(float expected, float actual, float tolerance)
    {
        return Math.Abs(expected - actual) <= tolerance;
    }

    private static bool Near(Vector3 expected, Vector3 actual, float tolerance)
    {
        return Near(expected.X, actual.X, tolerance) &&
            Near(expected.Y, actual.Y, tolerance) &&
            Near(expected.Z, actual.Z, tolerance);
    }

    private static bool Near(Matrix expected, Matrix actual, float tolerance)
    {
        return Near(expected.M11, actual.M11, tolerance) && Near(expected.M12, actual.M12, tolerance) &&
            Near(expected.M13, actual.M13, tolerance) && Near(expected.M14, actual.M14, tolerance) &&
            Near(expected.M21, actual.M21, tolerance) && Near(expected.M22, actual.M22, tolerance) &&
            Near(expected.M23, actual.M23, tolerance) && Near(expected.M24, actual.M24, tolerance) &&
            Near(expected.M31, actual.M31, tolerance) && Near(expected.M32, actual.M32, tolerance) &&
            Near(expected.M33, actual.M33, tolerance) && Near(expected.M34, actual.M34, tolerance) &&
            Near(expected.M41, actual.M41, tolerance) && Near(expected.M42, actual.M42, tolerance) &&
            Near(expected.M43, actual.M43, tolerance) && Near(expected.M44, actual.M44, tolerance);
    }

    private static bool Finite(NativeFirstPersonAnimationPose pose)
    {
        return Finite(pose.LeftHand) && Finite(pose.RightHand) &&
            Finite(pose.Staff) && Finite(pose.Weapon) &&
            !float.IsNaN(pose.Visibility) && !float.IsInfinity(pose.Visibility) &&
            !float.IsNaN(pose.MovementAmount) && !float.IsNaN(pose.CastAmount) &&
            !float.IsNaN(pose.AttackAmount) && !float.IsNaN(pose.LandingAmount) &&
            !float.IsNaN(pose.AirborneAmount);
    }

    private static bool Finite(NativeFirstPersonAnimationTransform transform)
    {
        return !float.IsNaN(transform.Translation.X) && !float.IsNaN(transform.Translation.Y) &&
            !float.IsNaN(transform.Translation.Z) && !float.IsNaN(transform.Rotation.X) &&
            !float.IsNaN(transform.Rotation.Y) && !float.IsNaN(transform.Rotation.Z) &&
            !float.IsInfinity(transform.Translation.X) && !float.IsInfinity(transform.Translation.Y) &&
            !float.IsInfinity(transform.Translation.Z) && !float.IsInfinity(transform.Rotation.X) &&
            !float.IsInfinity(transform.Rotation.Y) && !float.IsInfinity(transform.Rotation.Z);
    }

    private static NativeFirstPersonAnimationInput Input(float dt,
        float speed, float vertical, bool grounded, bool jumping)
    {
        NativeFirstPersonAnimationInput input = new NativeFirstPersonAnimationInput();
        input.DeltaSeconds = dt;
        input.HorizontalSpeed = speed;
        input.VerticalVelocity = vertical;
        input.Grounded = grounded;
        input.Jumping = jumping;
        return input;
    }

    private static void Step(NativeFirstPersonAnimation animation,
        ref NativeFirstPersonAnimationInput input, float dt,
        ref NativeFirstPersonAnimationPose pose)
    {
        input.DeltaSeconds = dt;
        Require(animation.Update(ref input, ref pose), "valid simulation step accepted");
        Require(Finite(pose), "all pose channels remain finite");
    }

    private static void Simulate(NativeFirstPersonAnimation animation,
        ref NativeFirstPersonAnimationInput input,
        ref NativeFirstPersonAnimationPose pose, float seconds, float dt)
    {
        int steps = (int)Math.Ceiling(seconds / dt);
        for (int i = 0; i < steps; i++)
        {
            float step = Math.Min(dt, seconds - i * dt);
            if (step <= 0f) break;
            Step(animation, ref input, step, ref pose);
        }
    }

    private static void TestResetAndValidation()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        animation.Reset();
        pose = animation.Pose;
        Require(pose.State == NativeFirstPersonAnimationState.Idle, "reset state is Idle");
        Require(pose.Visibility == 1f, "reset is visible");
        Require(Near(pose.LeftHand.Translation, Vector3.Zero, 0f), "reset left hand neutral");
        Require(Near(pose.RightHand.Rotation, Vector3.Zero, 0f), "reset right hand neutral");

        NativeFirstPersonAnimationInput input = Input(1f / 60f, 0f, 0f, true, false);
        Step(animation, ref input, 1f / 60f, ref pose);
        NativeFirstPersonAnimationPose before = pose;
        input.DeltaSeconds = float.NaN;
        Require(!animation.Update(ref input, ref pose), "NaN delta rejected");
        Require(Near(pose.LeftHand.Translation, before.LeftHand.Translation, 0f) &&
            pose.State == before.State, "rejected input preserves last good pose");
        input = Input(-1f, 0f, 0f, true, false);
        Require(!animation.Update(ref input, ref pose), "negative delta rejected");
        input = Input(0.3f, 0f, 0f, true, false);
        Require(!animation.Update(ref input, ref pose), "excessive delta rejected");
        input = Input(1f / 60f, float.NaN, 0f, true, false);
        Require(!animation.Update(ref input, ref pose), "NaN speed rejected");
        input = Input(1f / 60f, 0f, 0f, true, false);
        input.ViewYaw = float.PositiveInfinity;
        Require(!animation.Update(ref input, ref pose), "infinite yaw rejected");
        input = Input(0f, 0f, 0f, true, false);
        Step(animation, ref input, 0f, ref pose);
        Require(Near(pose.LeftHand.Translation, before.LeftHand.Translation, 0f),
            "zero delta cannot snap the pose");
    }

    private static void TestIdleBreathing()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 60f, 0f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        Simulate(animation, ref input, ref pose, 0.55f, 1f / 60f);
        Require(pose.State == NativeFirstPersonAnimationState.Idle, "idle state without movement/actions");
        Require(pose.MovementAmount < 0.001f, "idle has no movement bob");
        Require(Math.Abs(pose.LeftHand.Translation.Y) > 0.0001f, "left hand breathes");
        Require(Math.Abs(pose.RightHand.Translation.Y) > 0.0001f, "right hand breathes");
        Require(!Near(pose.LeftHand.Translation.Y, pose.RightHand.Translation.Y, 0.00001f),
            "hands have independent breathing phase");
        Require(pose.CastAmount == 0f && pose.AttackAmount == 0f && pose.LandingAmount == 0f,
            "idle has no action envelopes");

        NativeFirstPersonAnimation a = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimation b = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput ia = Input(1f / 120f, 0f, 0f, true, false);
        NativeFirstPersonAnimationInput ib = ia;
        NativeFirstPersonAnimationPose pa = new NativeFirstPersonAnimationPose();
        NativeFirstPersonAnimationPose pb = new NativeFirstPersonAnimationPose();
        Simulate(a, ref ia, ref pa, 0.2f, 1f / 120f);
        Simulate(b, ref ib, ref pb, 4.6f, 1f / 120f);
        Require(Near(pa.LeftHand.Translation, pb.LeftHand.Translation, 0.002f) &&
            Near(pa.RightHand.Translation, pb.RightHand.Translation, 0.002f),
            "breathing is periodic at 4.4 seconds; a=" + pa.LeftHand.Translation +
            " b=" + pb.LeftHand.Translation + " ar=" + pa.RightHand.Translation +
            " br=" + pb.RightHand.Translation);
    }

    private static void TestMovement()
    {
        NativeFirstPersonAnimation slow = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimation fast = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput slowInput = Input(1f / 60f, 1f, 0f, true, false);
        NativeFirstPersonAnimationInput fastInput = Input(1f / 60f, 4.5f, 0f, true, false);
        NativeFirstPersonAnimationPose slowPose = new NativeFirstPersonAnimationPose();
        NativeFirstPersonAnimationPose fastPose = new NativeFirstPersonAnimationPose();
        Simulate(slow, ref slowInput, ref slowPose, 1f, 1f / 60f);
        Simulate(fast, ref fastInput, ref fastPose, 1f, 1f / 60f);
        Require(slowPose.State == NativeFirstPersonAnimationState.Moving &&
            fastPose.State == NativeFirstPersonAnimationState.Moving, "speed produces Moving state");
        Require(fastPose.MovementAmount > slowPose.MovementAmount * 2f,
            "bob/sway amount scales with speed");
        Require(fastPose.MovementAmount > 0.95f, "movement damping converges near target");

        NativeFirstPersonAnimation still = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimation strafing = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput stillInput = Input(1f / 120f, 4.5f, 0f, true, false);
        NativeFirstPersonAnimationInput strafeInput = stillInput;
        strafeInput.Strafe = 0.8f;
        NativeFirstPersonAnimationPose stillPose = new NativeFirstPersonAnimationPose();
        NativeFirstPersonAnimationPose strafePose = new NativeFirstPersonAnimationPose();
        Simulate(still, ref stillInput, ref stillPose, 1f, 1f / 120f);
        Simulate(strafing, ref strafeInput, ref strafePose, 1f, 1f / 120f);
        Require(strafePose.LeftHand.Translation.X < stillPose.LeftHand.Translation.X &&
            strafePose.RightHand.Translation.X < stillPose.RightHand.Translation.X,
            "strafe adds directional sway to both hands");
        Require(Math.Abs(strafePose.Staff.Rotation.Z) > 0.00001f &&
            !Near(strafePose.Staff.Translation, strafePose.LeftHand.Translation, 0.00001f),
            "staff has separate item-only inertia");

        float minimum = fastPose.LeftHand.Translation.Y;
        float maximum = minimum;
        float largestStep = 0f;
        Vector3 previous = fastPose.LeftHand.Translation;
        for (int i = 0; i < 120; i++)
        {
            Step(fast, ref fastInput, 1f / 120f, ref fastPose);
            minimum = Math.Min(minimum, fastPose.LeftHand.Translation.Y);
            maximum = Math.Max(maximum, fastPose.LeftHand.Translation.Y);
            largestStep = Math.Max(largestStep, Vector3.Distance(previous, fastPose.LeftHand.Translation));
            previous = fastPose.LeftHand.Translation;
        }
        Require(maximum - minimum > 0.01f, "walking has visible vertical bob");
        Require(largestStep < 0.01f, "walking pose has no frame-to-frame snap");

        NativeFirstPersonAnimationPose moving = fastPose;
        fastInput.HorizontalSpeed = 0f;
        Step(fast, ref fastInput, 1f / 60f, ref fastPose);
        Require(Vector3.Distance(moving.LeftHand.Translation, fastPose.LeftHand.Translation) < 0.01f,
            "stopping starts with continuous damping");
        Simulate(fast, ref fastInput, ref fastPose, 1.5f, 1f / 60f);
        Require(fastPose.State == NativeFirstPersonAnimationState.Idle && fastPose.MovementAmount < 0.001f,
            "movement settles back to Idle");
    }

    private static void TestCastRisingEdge()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 120f, 0f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        Simulate(animation, ref input, ref pose, 0.2f, 1f / 120f);
        input.Casting = true;
        Step(animation, ref input, 0f, ref pose);
        Require(pose.CastAmount == 0f, "cast rising edge starts at zero envelope");
        Simulate(animation, ref input, ref pose, 0.08f, 1f / 120f);
        Require(pose.State == NativeFirstPersonAnimationState.Casting && pose.CastAmount > 0.2f,
            "cast rising edge creates eased pulse");
        Require(pose.LeftHand.Translation.Z < -0.005f && pose.RightHand.Translation.Z < -0.005f,
            "cast pulse moves both hands forward");
        Require(pose.Staff.Translation.Z < -0.001f && pose.Staff.Rotation.X < -0.001f,
            "staff receives a distinct cast transform");
        Simulate(animation, ref input, ref pose, 0.8f, 1f / 120f);
        Require(pose.CastAmount == 0f && pose.State == NativeFirstPersonAnimationState.Idle,
            "held cast does not retrigger after its pulse");
        input.Casting = false;
        Step(animation, ref input, 1f / 120f, ref pose);
        input.Casting = true;
        Simulate(animation, ref input, ref pose, 0.08f, 1f / 120f);
        Require(pose.CastAmount > 0.2f, "release and new rising edge retrigger cast");

        NativeFirstPersonAnimation queued = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput queuedInput = Input(1f / 120f, 0f, 0f, true, false);
        NativeFirstPersonAnimationPose queuedPose = new NativeFirstPersonAnimationPose();
        queuedInput.Casting = true;
        Simulate(queued, ref queuedInput, ref queuedPose, 0.02f, 1f / 120f);
        queuedInput.Casting = false;
        Step(queued, ref queuedInput, 1f / 120f, ref queuedPose);
        queuedInput.Casting = true;
        bool secondPulse = false;
        for (int i = 0; i < 70; i++)
        {
            Step(queued, ref queuedInput, 1f / 120f, ref queuedPose);
            if (i > 45 && queuedPose.CastAmount > 0.1f) secondPulse = true;
        }
        Require(secondPulse, "quick re-press queues one continuous follow-up pulse");
    }

    private static void TestAttackRecoil()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 120f, 0f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        Simulate(animation, ref input, ref pose, 0.2f, 1f / 120f);
        input.Attacking = true;
        Simulate(animation, ref input, ref pose, 0.065f, 1f / 120f);
        Require(pose.State == NativeFirstPersonAnimationState.Attacking && pose.AttackAmount > 0.2f,
            "attack rising edge produces recoil");
        Require(pose.RightHand.Translation.Z > 0.005f && pose.RightHand.Rotation.X > 0.01f,
            "right hand recoils toward camera and pitches");
        Require(pose.Weapon.Translation.Z > 0.005f && pose.Weapon.Rotation.X > pose.RightHand.Rotation.X,
            "weapon has independent stronger recoil");
        Require(pose.LeftHand.Translation.Z < 0f, "left hand counterbalances attack");
        Simulate(animation, ref input, ref pose, 0.6f, 1f / 120f);
        Require(pose.AttackAmount == 0f, "held attack does not become a permanent recoil");
        input.Attacking = false;
        Step(animation, ref input, 1f / 120f, ref pose);
        input.Attacking = true;
        Simulate(animation, ref input, ref pose, 0.065f, 1f / 120f);
        Require(pose.AttackAmount > 0.2f, "new attack edge retriggers recoil");
    }

    private static void TestJumpAndLanding()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 120f, 2f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        Simulate(animation, ref input, ref pose, 0.2f, 1f / 120f);
        input.Jumping = true;
        input.Grounded = false;
        input.VerticalVelocity = 6.25f;
        Simulate(animation, ref input, ref pose, 0.12f, 1f / 120f);
        Require(pose.State == NativeFirstPersonAnimationState.Airborne && pose.AirborneAmount > 0.5f,
            "jump enters Airborne");
        Require(pose.LeftHand.Translation.Y < -0.01f && pose.RightHand.Translation.Y < -0.01f,
            "jump lowers and spreads hands without native clip changes");
        input.VerticalVelocity = -7.5f;
        Simulate(animation, ref input, ref pose, 0.25f, 1f / 120f);
        input.Jumping = false;
        input.Grounded = true;
        input.VerticalVelocity = 0f;
        Step(animation, ref input, 1f / 120f, ref pose);
        Require(pose.State == NativeFirstPersonAnimationState.Landing && pose.LandingAmount > 0.05f,
            "air-to-ground edge starts landing envelope");
        Require(pose.LeftHand.Translation.Y < -0.02f && pose.LeftHand.Rotation.X > 0.01f,
            "landing adds smooth dip/pitch");
        Simulate(animation, ref input, ref pose, 0.6f, 1f / 120f);
        Require(pose.LandingAmount == 0f && pose.AirborneAmount < 0.001f,
            "landing settles completely");
        Require(pose.State == NativeFirstPersonAnimationState.Moving,
            "landing returns to speed-driven movement state");
    }

    private static void TestDeathAndRevival()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 120f, 3f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        Simulate(animation, ref input, ref pose, 0.3f, 1f / 120f);
        input.Casting = true;
        Step(animation, ref input, 1f / 120f, ref pose);
        input.Dead = true;
        Step(animation, ref input, 1f / 120f, ref pose);
        Require(pose.State == NativeFirstPersonAnimationState.Dying && pose.Visibility > 0.9f,
            "death starts with a continuous visible fade");
        Require(pose.CastAmount == 0f && pose.AttackAmount == 0f,
            "death cancels action envelopes");
        Simulate(animation, ref input, ref pose, 0.14f, 1f / 120f);
        Require(pose.Visibility > 0f && pose.Visibility < 0.9f, "death fade is partially transparent");
        Simulate(animation, ref input, ref pose, 0.2f, 1f / 120f);
        Require(pose.State == NativeFirstPersonAnimationState.Hidden && pose.Visibility == 0f,
            "death ends fully hidden, never as a ghost");
        Simulate(animation, ref input, ref pose, 0.2f, 1f / 120f);
        Require(pose.Visibility == 0f && pose.State == NativeFirstPersonAnimationState.Hidden,
            "hidden death state is stable");
        input.Dead = false;
        Step(animation, ref input, 1f / 120f, ref pose);
        Require(pose.State == NativeFirstPersonAnimationState.Reviving &&
            pose.Visibility > 0f && pose.Visibility < 0.1f,
            "revival fades in from hidden without snapping");
        Simulate(animation, ref input, ref pose, 0.3f, 1f / 120f);
        Require(pose.Visibility == 1f && pose.State != NativeFirstPersonAnimationState.Hidden,
            "revival reaches full visibility");
    }

    private static void TestStatePriorityAndFrameRate()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 120f, 4f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        input.Casting = true;
        input.Attacking = true;
        Step(animation, ref input, 1f / 120f, ref pose);
        Require(pose.State == NativeFirstPersonAnimationState.Attacking,
            "attack has priority over cast in reported state");
        Require(pose.CastAmount > 0f && pose.AttackAmount > 0f,
            "simultaneous action envelopes still compose independently");
        input.Dead = true;
        Step(animation, ref input, 1f / 120f, ref pose);
        Require(pose.State == NativeFirstPersonAnimationState.Dying,
            "death has highest state priority");

        NativeFirstPersonAnimation a = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimation b = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput ia = Input(1f / 120f, 4.5f, 0f, true, false);
        NativeFirstPersonAnimationInput ib = Input(1f / 30f, 4.5f, 0f, true, false);
        ia.Strafe = 0.5f;
        ib.Strafe = 0.5f;
        ia.ViewYaw = 0.3f;
        ib.ViewYaw = 0.3f;
        ia.ViewPitch = -0.1f;
        ib.ViewPitch = -0.1f;
        NativeFirstPersonAnimationPose pa = new NativeFirstPersonAnimationPose();
        NativeFirstPersonAnimationPose pb = new NativeFirstPersonAnimationPose();
        Simulate(a, ref ia, ref pa, 2f, 1f / 120f);
        Simulate(b, ref ib, ref pb, 2f, 1f / 30f);
        Require(Near(pa.MovementAmount, pb.MovementAmount, 0.0001f),
            "exponential damping is frame-rate independent");
        Require(Near(pa.LeftHand.Translation, pb.LeftHand.Translation, 0.004f) &&
            Near(pa.RightHand.Rotation, pb.RightHand.Rotation, 0.004f) &&
            Near(pa.Staff.Translation, pb.Staff.Translation, 0.004f),
            "120Hz and 30Hz deterministic traces agree within float32 phase tolerance");
    }

    private static void TestCameraComposition()
    {
        Matrix world = Matrix.CreateRotationY(0.4f) * Matrix.CreateTranslation(7f, 2f, 15f);
        Vector3 hand = new Vector3(7.4f, 1.2f, 15.3f);
        Vector3 offset = new Vector3(-0.18f, -0.06f, -0.06f);
        NativeFirstPersonAnimationTransform neutral =
            new NativeFirstPersonAnimationTransform(Vector3.Zero, Vector3.Zero);
        Matrix handCamera;
        Require(NativeFirstPersonAnimation.TryBuildHandCamera(world, hand, offset,
            ref neutral, out handCamera), "neutral hand camera accepted");
        Matrix expectedHand = world * Matrix.CreateTranslation(offset);
        Require(Near(handCamera, expectedHand, 0.0001f),
            "neutral animation preserves legacy camera placement");

        NativeFirstPersonAnimationTransform translated =
            new NativeFirstPersonAnimationTransform(new Vector3(0.02f, -0.03f, -0.04f), Vector3.Zero);
        Require(NativeFirstPersonAnimation.TryBuildHandCamera(world, hand, offset,
            ref translated, out handCamera), "translated hand camera accepted");
        Vector3 socket = Vector3.Transform(hand, handCamera);
        Vector3 baseSocket = Vector3.Transform(hand, expectedHand);
        Require(Near(socket, baseSocket + translated.Translation, 0.0001f),
            "hand translation is camera-space after native socket");

        NativeFirstPersonAnimationTransform rotated =
            new NativeFirstPersonAnimationTransform(Vector3.Zero, new Vector3(0.1f, -0.08f, 0.12f));
        Require(NativeFirstPersonAnimation.TryBuildHandCamera(world, hand, offset,
            ref rotated, out handCamera), "rotated hand camera accepted");
        Require(Near(Vector3.Transform(hand, handCamera), baseSocket, 0.0001f),
            "hand rotation pivots around genuine native socket");

        Matrix itemWorld = Matrix.CreateRotationZ(0.3f) * Matrix.CreateTranslation(hand);
        Matrix itemVisual;
        Require(NativeFirstPersonAnimation.TryBuildItemVisual(itemWorld, expectedHand,
            ref neutral, 0.70f, out itemVisual), "neutral item visual accepted");
        Matrix expectedItem = Matrix.CreateScale(0.70f) * itemWorld * expectedHand;
        Require(Near(itemVisual, expectedItem, 0.0001f),
            "neutral item animation preserves legacy scale and grip");
        Require(Near(Vector3.Transform(Vector3.Zero, itemVisual),
            Vector3.Transform(Vector3.Zero, expectedItem), 0.0001f),
            "original item grip remains attached");

        Require(NativeFirstPersonAnimation.TryBuildItemVisual(itemWorld, expectedHand,
            ref rotated, 0.70f, out itemVisual), "rotated item visual accepted");
        Require(Near(Vector3.Transform(Vector3.Zero, itemVisual),
            Vector3.Transform(Vector3.Zero, expectedItem), 0.0001f),
            "item-only rotation pivots around original grip");
        Require(NativeFirstPersonAnimation.TryBuildItemVisual(itemWorld, expectedHand,
            ref translated, 0.70f, out itemVisual), "translated item visual accepted");
        Require(Near(Vector3.Transform(Vector3.Zero, itemVisual),
            Vector3.Transform(Vector3.Zero, expectedItem) + translated.Translation, 0.0001f),
            "item-only translation is separate camera-space delta");

        NativeFirstPersonAnimationTransform invalid = new NativeFirstPersonAnimationTransform(
            new Vector3(float.NaN, 0f, 0f), Vector3.Zero);
        Require(!NativeFirstPersonAnimation.TryBuildHandCamera(world, hand, offset,
            ref invalid, out handCamera), "nonfinite hand transform rejected");
        Require(!NativeFirstPersonAnimation.TryBuildItemVisual(itemWorld, expectedHand,
            ref invalid, 0.70f, out itemVisual), "nonfinite item transform rejected");
        Require(!NativeFirstPersonAnimation.TryBuildHandCamera(Matrix.CreateScale(0f), hand,
            offset, ref neutral, out handCamera), "singular camera transform rejected");
    }

    private static void TestNoSteadyStateAllocation()
    {
        NativeFirstPersonAnimation animation = new NativeFirstPersonAnimation();
        NativeFirstPersonAnimationInput input = Input(1f / 60f, 4f, 0f, true, false);
        NativeFirstPersonAnimationPose pose = new NativeFirstPersonAnimationPose();
        input.Casting = true;
        for (int i = 0; i < 500; i++) animation.Update(ref input, ref pose);
        input.Casting = false;
        int collections = GC.CollectionCount(0);
        for (int i = 0; i < 20000; i++)
        {
            input.HorizontalSpeed = (i & 1) == 0 ? 4f : 0f;
            animation.Update(ref input, ref pose);
        }
        Require(GC.CollectionCount(0) == collections,
            "20,000 steady-state updates allocate no GC-collected memory");

        Matrix world = Matrix.CreateTranslation(3f, 1f, 8f);
        Vector3 hand = new Vector3(3.2f, 1f, 8.2f);
        Vector3 offset = new Vector3(-0.1f, -0.1f, 0f);
        NativeFirstPersonAnimationTransform transform =
            new NativeFirstPersonAnimationTransform(new Vector3(0.01f, 0f, -0.02f),
                new Vector3(0.02f, 0f, 0.01f));
        Matrix result;
        collections = GC.CollectionCount(0);
        for (int i = 0; i < 20000; i++)
        {
            NativeFirstPersonAnimation.TryBuildHandCamera(world, hand, offset,
                ref transform, out result);
            NativeFirstPersonAnimation.TryBuildItemVisual(world, world,
                ref transform, 0.7f, out result);
        }
        Require(GC.CollectionCount(0) == collections,
            "40,000 camera composition calls allocate no GC-collected memory");
    }

    public static int Main()
    {
        try
        {
            TestResetAndValidation();
            TestIdleBreathing();
            TestMovement();
            TestCastRisingEdge();
            TestAttackRecoil();
            TestJumpAndLanding();
            TestDeathAndRevival();
            TestStatePriorityAndFrameRate();
            TestCameraComposition();
            TestNoSteadyStateAllocation();
            Console.WriteLine("PASS NativeFirstPersonAnimation deterministic scenarios=" + count);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.ToString());
            return 1;
        }
    }
}
