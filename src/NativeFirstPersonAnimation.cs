// Independent, deterministic first-person animation layer.
// CPU-only camera-space poses: this class never reads or writes Avatar,
// Item, AnimationController, clips, skeleton bones or original animations.
// .NET Framework 2.0 / XNA 3.1 compatible; Update and matrix helpers allocate
// no managed memory. All distances are camera-space metres, angles radians.
using System;
using Microsoft.Xna.Framework;

namespace FirstPersonMod.Research.Hands
{
    public enum NativeFirstPersonAnimationState
    {
        Idle,
        Moving,
        Casting,
        Attacking,
        Airborne,
        Landing,
        Dying,
        Reviving,
        Hidden
    }

    // Simulation input, supplied by the renderer without reflection in the
    // animation layer. Speed is horizontal m/s; positive VerticalVelocity is up.
    public struct NativeFirstPersonAnimationInput
    {
        public float DeltaSeconds;
        public float HorizontalSpeed;
        public float VerticalVelocity;
        public float Strafe;
        public float ViewYaw;
        public float ViewPitch;
        public bool Grounded;
        public bool Jumping;
        public bool Casting;
        public bool SelfCasting;
        public bool Attacking;
        public bool Dead;
    }

    // Translation is applied after rotation about the native grip/socket.
    // Rotation is camera-space Euler XYZ, composed Y * X * Z (row vectors).
    public struct NativeFirstPersonAnimationTransform
    {
        public Vector3 Translation;
        public Vector3 Rotation;

        public NativeFirstPersonAnimationTransform(Vector3 translation, Vector3 rotation)
        {
            Translation = translation;
            Rotation = rotation;
        }
    }

    public struct NativeFirstPersonAnimationPose
    {
        public NativeFirstPersonAnimationState State;
        public float Visibility;
        public float MovementAmount;
        public float CastAmount;
        public float SelfAmount;
        public float AttackAmount;
        public float LandingAmount;
        public float AirborneAmount;
        public NativeFirstPersonAnimationTransform LeftHand;
        public NativeFirstPersonAnimationTransform RightHand;
        // Staff/Weapon are ADDITIONAL grip-relative camera-space transforms,
        // composed after their corresponding hand group. This provides item
        // inertia/recoil without applying hand motion twice.
        public NativeFirstPersonAnimationTransform Staff;
        public NativeFirstPersonAnimationTransform Weapon;
    }

    public sealed class NativeFirstPersonAnimation
    {
        private const float TwoPi = 6.28318530718f;
        private const float ReferenceSpeed = 4.5f;
        private const float ReferenceUpVelocity = 6.25f;
        private const float CastDuration = 0.42f;
        private const float AttackDuration = 0.34f;
        private const float LandingDuration = 0.38f;
        private const float DeathDuration = 0.28f;
        private const float ReviveDuration = 0.22f;
        private const float MaximumDelta = 0.25f;

        private NativeFirstPersonAnimationPose pose;
        private bool initialized;
        private bool hasPreviousInput;
        private bool previousCasting;
        private bool previousAttacking;
        private bool previousGrounded;
        private bool previousJumping;
        private bool previousDead;
        private bool castPending;
        private bool attackPending;
        private float castAge;
        private float heldCast;
        private float selfAge, selfStart;
        private bool previousSelf;
        private float attackAge;
        private float landingAge;
        private float deathAge;
        private float reviveAge;
        private float landingStrength;
        private float fallSpeed;
        private float previousVerticalVelocity;
        private float movementAmount;
        private float strafeAmount;
        private float verticalAmount;
        private float airborneAmount;
        private float idlePhase;
        private float stridePhase;
        private float smoothYaw;
        private float smoothPitch;
        private bool reviving;

        public NativeFirstPersonAnimationPose Pose { get { return pose; } }

        public NativeFirstPersonAnimation()
        {
            Reset();
        }

        public void Reset()
        {
            pose = new NativeFirstPersonAnimationPose();
            pose.State = NativeFirstPersonAnimationState.Idle;
            pose.Visibility = 1f;
            initialized = false;
            hasPreviousInput = false;
            previousCasting = false;
            previousAttacking = false;
            previousGrounded = false;
            previousJumping = false;
            previousDead = false;
            castPending = false;
            attackPending = false;
            castAge = CastDuration;
            heldCast = 0f;
            previousSelf = false;
            selfAge = 1f;
            selfStart = 0f;
            attackAge = AttackDuration;
            landingAge = LandingDuration;
            deathAge = DeathDuration;
            reviveAge = ReviveDuration;
            landingStrength = 0f;
            fallSpeed = 0f;
            previousVerticalVelocity = 0f;
            movementAmount = 0f;
            strafeAmount = 0f;
            verticalAmount = 0f;
            airborneAmount = 0f;
            idlePhase = 0f;
            stridePhase = 0f;
            smoothYaw = 0f;
            smoothPitch = 0f;
            reviving = false;
        }

        // Returns false for nonfinite/implausible input and leaves the last
        // good pose untouched. No strings, arrays, boxing or other allocation.
        public bool Update(ref NativeFirstPersonAnimationInput input,
            ref NativeFirstPersonAnimationPose output)
        {
            if (!Finite(input.DeltaSeconds) || input.DeltaSeconds < 0f ||
                input.DeltaSeconds > MaximumDelta ||
                !Finite(input.HorizontalSpeed) || !Finite(input.VerticalVelocity) ||
                !Finite(input.Strafe) || !Finite(input.ViewYaw) ||
                !Finite(input.ViewPitch))
                return false;

            float dt = input.DeltaSeconds;
            if (!initialized)
            {
                smoothYaw = input.ViewYaw;
                smoothPitch = Clamp(input.ViewPitch, -1.45f, 1.45f);
                initialized = true;
            }

            bool died = input.Dead && !previousDead;
            bool revived = !input.Dead && previousDead;
            if (died || revived)
            {
                selfAge = 1f;
                selfStart = heldCast = 0f;
                previousSelf = false;
                pose.SelfAmount = 0f;
            }
            if (died)
            {
                deathAge = 0f;
                reviveAge = ReviveDuration;
                reviving = false;
                castPending = false;
                attackPending = false;
                castAge = CastDuration;
                attackAge = AttackDuration;
                landingAge = LandingDuration;
            }
            else if (revived)
            {
                reviveAge = 0f;
                reviving = true;
                movementAmount = 0f;
                strafeAmount = 0f;
                verticalAmount = 0f;
                airborneAmount = 0f;
                fallSpeed = 0f;
                castAge = CastDuration;
                attackAge = AttackDuration;
                landingAge = LandingDuration;
                castPending = false;
                attackPending = false;
            }

            idlePhase += dt * TwoPi / 4.4f;
            if (idlePhase > TwoPi) idlePhase %= TwoPi;

            float speedTarget = Clamp(input.HorizontalSpeed / ReferenceSpeed, 0f, 1f);
            movementAmount = Damp(movementAmount, speedTarget, 9f, dt);
            strafeAmount = Damp(strafeAmount, Clamp(input.Strafe, -1f, 1f), 10f, dt);
            verticalAmount = Damp(verticalAmount,
                Clamp(input.VerticalVelocity / ReferenceUpVelocity, -1.5f, 1.5f), 11f, dt);
            stridePhase += dt * TwoPi * (0.72f + 0.58f * movementAmount);
            if (stridePhase > TwoPi) stridePhase %= TwoPi;

            float yawDelta = WrapAngle(input.ViewYaw - smoothYaw);
            smoothYaw = WrapAngle(smoothYaw + yawDelta * (1f - (float)Math.Exp(-13f * dt)));
            smoothPitch = Damp(smoothPitch, Clamp(input.ViewPitch, -1.45f, 1.45f), 13f, dt);
            float yawLag = Clamp(WrapAngle(smoothYaw - input.ViewYaw), -0.35f, 0.35f);
            float pitchLag = Clamp(smoothPitch - input.ViewPitch, -0.35f, 0.35f);

            bool airborne = input.Jumping || !input.Grounded;
            if (airborne)
            {
                fallSpeed = Math.Max(fallSpeed, Math.Max(0f, -input.VerticalVelocity));
                if (hasPreviousInput && previousGrounded && !input.Grounded)
                    fallSpeed = Math.Max(fallSpeed, Math.Max(0f, -previousVerticalVelocity));
            }
            airborneAmount = Damp(airborneAmount, airborne ? 1f : 0f, 12f, dt);

            if (hasPreviousInput && !airborne &&
                (previousJumping || !previousGrounded) && input.Grounded)
            {
                landingAge = 0f;
                landingStrength = Clamp(fallSpeed / 7.5f, 0.28f, 1f);
                fallSpeed = 0f;
            }
            landingAge += dt;
            float landingAmount = Pulse(landingAge, LandingDuration, 0.16f) * landingStrength;

            if (reviving)
            {
                reviveAge += dt;
                if (reviveAge >= ReviveDuration)
                {
                    reviving = false;
                    reviveAge = ReviveDuration;
                }
            }

            float castAmount = 0f, selfAmount = 0f;
            float attackAmount = 0f;
            float visibility = 1f;
            float deathAmount = 0f;
            if (input.Dead)
            {
                deathAge += dt;
                deathAmount = SmoothStep(0f, 1f, Clamp(deathAge / DeathDuration, 0f, 1f));
                visibility = 1f - deathAmount;
                castAmount = 0f;
                attackAmount = 0f;
                landingAmount = 0f;
                airborneAmount = Damp(airborneAmount, 0f, 18f, dt);
            }
            else
            {
                deathAge = DeathDuration;
                if (reviving)
                    visibility = SmoothStep(0f, 1f, Clamp(reviveAge / ReviveDuration, 0f, 1f));
                // Pull the staff inward even on a one-tick armor cast. Hold the
                // pose while healing, then settle without a second thrust.
                if (input.SelfCasting && !previousSelf)
                {
                    selfAge = 0f;
                    selfStart = pose.SelfAmount;
                    castAge = CastDuration;
                    castPending = false;
                    heldCast = 0f;
                }
                previousSelf = input.SelfCasting;
                selfAge = Math.Min(input.SelfCasting ? .31f : 1f, selfAge + dt);
                selfAmount = (selfStart + (1f - selfStart) * SmoothStep(0f,.215f,selfAge))
                    * (1f - SmoothStep(.31f,.65f,selfAge));
                bool forward = input.Casting && !input.SelfCasting;
                castAmount = AdvancePulse(forward, ref previousCasting,
                    ref castAge, ref castPending, dt, CastDuration, 0.24f);
                // Maintain the casting pose for continuous spells. A tap can
                // still play the short impulse before the arm returns.
                heldCast = Damp(heldCast, forward ? .76f : 0f, 19f, dt);
                if (heldCast < .0001f) heldCast = 0f;
                castAmount = Math.Max(heldCast, .82f * castAmount);
                selfAmount *= 1f - SmoothStep(0f, .74f, castAmount);
                attackAmount = AdvancePulse(input.Attacking, ref previousAttacking,
                    ref attackAge, ref attackPending, dt, AttackDuration, 0.18f);
            }

            Vector3 leftTranslation = Vector3.Zero;
            Vector3 rightTranslation = Vector3.Zero;
            Vector3 leftRotation = Vector3.Zero;
            Vector3 rightRotation = Vector3.Zero;
            Vector3 staffTranslation = Vector3.Zero;
            Vector3 weaponTranslation = Vector3.Zero;
            Vector3 staffRotation = Vector3.Zero;
            Vector3 weaponRotation = Vector3.Zero;

            if (!input.Dead && !reviving)
            {
                float breath = (float)Math.Sin(idlePhase);
                float rightBreath = (float)Math.Sin(idlePhase + 0.42f);
                leftTranslation.Y += 0.010f * breath;
                rightTranslation.Y += 0.009f * rightBreath;
                leftRotation.X += 0.008f * breath;
                rightRotation.X += 0.007f * rightBreath;

                float stride = stridePhase;
                float bob = (1f - (float)Math.Cos(stride * 2f)) * 0.5f;
                float sway = (float)Math.Sin(stride);
                leftTranslation.X += (-0.020f * sway - 0.012f * strafeAmount - 0.030f * yawLag) * movementAmount;
                rightTranslation.X += (0.020f * sway - 0.010f * strafeAmount - 0.030f * yawLag) * movementAmount;
                leftTranslation.Y += -0.018f * bob * movementAmount + 0.020f * pitchLag * movementAmount;
                rightTranslation.Y += -0.016f * bob * movementAmount + 0.020f * pitchLag * movementAmount;
                leftTranslation.Z += 0.006f * (float)Math.Cos(stride * 2f) * movementAmount;
                rightTranslation.Z -= 0.006f * (float)Math.Cos(stride * 2f) * movementAmount;
                leftRotation.Z += (0.018f * sway + 0.012f * strafeAmount) * movementAmount;
                rightRotation.Z += (-0.018f * sway + 0.010f * strafeAmount) * movementAmount;
                leftRotation.Y += -0.070f * yawLag * movementAmount;
                rightRotation.Y += -0.070f * yawLag * movementAmount;
                leftRotation.X += -0.045f * pitchLag * movementAmount;
                rightRotation.X += -0.045f * pitchLag * movementAmount;

                float air = airborneAmount;
                leftTranslation.Y += (-0.042f + 0.022f * verticalAmount) * air;
                rightTranslation.Y += (-0.036f + 0.019f * verticalAmount) * air;
                leftTranslation.X += 0.012f * air;
                rightTranslation.X += 0.008f * air;
                leftRotation.X += -0.070f * verticalAmount * air;
                rightRotation.X += -0.060f * verticalAmount * air;
                leftRotation.Z += 0.040f * air;
                rightRotation.Z -= 0.040f * air;

                float land = landingAmount;
                leftTranslation.Y -= 0.048f * land;
                rightTranslation.Y -= 0.044f * land;
                leftRotation.X += 0.095f * land;
                rightRotation.X += 0.085f * land;
                staffTranslation.Y -= 0.018f * land;
                staffRotation.X += 0.045f * land;
                weaponTranslation.Y -= 0.014f * land;
                weaponRotation.X += 0.075f * land;

                float cast = castAmount;
                leftTranslation.Z -= 0.058f * cast;
                rightTranslation.Z -= 0.072f * cast;
                leftTranslation.Y += 0.022f * cast;
                rightTranslation.Y += 0.014f * cast;
                rightTranslation += new Vector3(.052f,-.135f,-.012f) * selfAmount;
                leftRotation.X -= 0.095f * cast;
                rightRotation.X -= 0.120f * cast;
                leftRotation.Z -= 0.025f * cast;
                rightRotation.Z += 0.025f * cast;
                staffTranslation.Z -= 0.028f * cast;
                staffTranslation.Y += 0.010f * cast;
                staffRotation.X -= 0.065f * cast;
                staffRotation.Z += 0.035f * cast;

                float attack = attackAmount;
                rightTranslation.Z += 0.088f * attack;
                rightTranslation.X += 0.026f * attack;
                rightTranslation.Y += 0.010f * attack;
                rightRotation.X += 0.165f * attack;
                rightRotation.Z -= 0.075f * attack;
                leftTranslation.Z -= 0.018f * attack;
                leftRotation.Z += 0.022f * attack;
                weaponTranslation.Z += 0.062f * attack;
                weaponTranslation.X += 0.012f * attack;
                weaponRotation.X += 0.210f * attack;
                weaponRotation.Z -= 0.045f * attack;

                // Item-only inertia is deliberately smaller than hand motion:
                // the item already inherits the complete corresponding hand.
                float itemSway = (float)Math.Sin(stride + 0.65f);
                float itemBob = (1f - (float)Math.Cos((stride + 0.65f) * 2f)) * 0.5f;
                staffTranslation.X -= 0.009f * itemSway * movementAmount;
                staffTranslation.Y -= 0.007f * itemBob * movementAmount;
                staffRotation.Z += 0.022f * itemSway * movementAmount;
                weaponTranslation.X -= 0.007f * itemSway * movementAmount;
                weaponTranslation.Y -= 0.006f * itemBob * movementAmount;
                weaponRotation.Z += 0.018f * itemSway * movementAmount;
            }

            if (input.Dead)
            {
                leftTranslation.Y -= 0.17f * deathAmount;
                rightTranslation.Y -= 0.15f * deathAmount;
                leftTranslation.Z += 0.035f * deathAmount;
                rightTranslation.Z += 0.035f * deathAmount;
                leftRotation.X += 0.20f * deathAmount;
                rightRotation.X += 0.18f * deathAmount;
                leftRotation.Z += 0.42f * deathAmount;
                rightRotation.Z -= 0.42f * deathAmount;
                staffTranslation.Y -= 0.10f * deathAmount;
                weaponTranslation.Y -= 0.09f * deathAmount;
                staffRotation.X += 0.15f * deathAmount;
                weaponRotation.X += 0.15f * deathAmount;
            }

            pose.LeftHand.Translation = DampVector(pose.LeftHand.Translation,
                leftTranslation, 19f, dt);
            pose.RightHand.Translation = DampVector(pose.RightHand.Translation,
                rightTranslation, 21f, dt);
            pose.LeftHand.Rotation = DampVector(pose.LeftHand.Rotation,
                leftRotation, 20f, dt);
            pose.RightHand.Rotation = DampVector(pose.RightHand.Rotation,
                rightRotation, 22f, dt);
            pose.Staff.Translation = DampVector(pose.Staff.Translation,
                staffTranslation, 14f, dt);
            pose.Weapon.Translation = DampVector(pose.Weapon.Translation,
                weaponTranslation, 18f, dt);
            pose.Staff.Rotation = DampVector(pose.Staff.Rotation,
                staffRotation, 15f, dt);
            pose.Weapon.Rotation = DampVector(pose.Weapon.Rotation,
                weaponRotation, 20f, dt);

            pose.MovementAmount = movementAmount;
            pose.CastAmount = castAmount;
            pose.SelfAmount = selfAmount;
            pose.AttackAmount = attackAmount;
            pose.LandingAmount = landingAmount;
            pose.AirborneAmount = airborneAmount;
            pose.Visibility = Clamp(visibility, 0f, 1f);
            pose.State = DetermineState(input, Math.Max(castAmount, selfAmount), attackAmount, landingAmount);

            previousCasting = input.Casting && !input.SelfCasting;
            previousAttacking = input.Attacking;
            previousGrounded = input.Grounded;
            previousJumping = input.Jumping;
            previousDead = input.Dead;
            previousVerticalVelocity = input.VerticalVelocity;
            hasPreviousInput = true;
            output = pose;
            return true;
        }

        private NativeFirstPersonAnimationState DetermineState(
            NativeFirstPersonAnimationInput input, float cast, float attack, float land)
        {
            if (input.Dead)
                return pose.Visibility <= 0.0001f ?
                    NativeFirstPersonAnimationState.Hidden : NativeFirstPersonAnimationState.Dying;
            if (reviving)
                return NativeFirstPersonAnimationState.Reviving;
            if (attack > 0.0001f) return NativeFirstPersonAnimationState.Attacking;
            if (cast > 0.0001f) return NativeFirstPersonAnimationState.Casting;
            if (land > 0.0001f) return NativeFirstPersonAnimationState.Landing;
            if (input.Jumping || !input.Grounded)
                return NativeFirstPersonAnimationState.Airborne;
            if (movementAmount > 0.02f) return NativeFirstPersonAnimationState.Moving;
            return NativeFirstPersonAnimationState.Idle;
        }

        private static float AdvancePulse(bool held, ref bool previous,
            ref float age, ref bool pending, float dt, float duration, float attackPortion)
        {
            bool rising = held && !previous;
            if (rising)
            {
                if (age < duration) pending = true;
                else age = 0f;
            }
            previous = held;
            age += dt;
            if (age >= duration)
            {
                if (pending && held)
                {
                    age = 0f;
                    pending = false;
                }
                else
                {
                    age = duration;
                    if (!held) pending = false;
                }
            }
            return Pulse(age, duration, attackPortion);
        }

        private static float Pulse(float age, float duration, float attackPortion)
        {
            if (age <= 0f || age >= duration) return 0f;
            float t = age / duration;
            if (t <= attackPortion)
                return SmoothStep(0f, 1f, t / attackPortion);
            return 1f - SmoothStep(0f, 1f, (t - attackPortion) / (1f - attackPortion));
        }

        private static float SmoothStep(float edge0, float edge1, float value)
        {
            float t = Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static float Damp(float current, float target, float response, float dt)
        {
            if (dt <= 0f) return current;
            return current + (target - current) * (1f - (float)Math.Exp(-response * dt));
        }

        private static Vector3 DampVector(Vector3 current, Vector3 target,
            float response, float dt)
        {
            if (dt <= 0f) return current;
            float amount = 1f - (float)Math.Exp(-response * dt);
            return new Vector3(
                current.X + (target.X - current.X) * amount,
                current.Y + (target.Y - current.Y) * amount,
                current.Z + (target.Z - current.Z) * amount);
        }

        private static float WrapAngle(float angle)
        {
            angle %= TwoPi;
            if (angle > 3.14159265359f) angle -= TwoPi;
            if (angle < -3.14159265359f) angle += TwoPi;
            return angle;
        }

        private static float Clamp(float value, float minimum, float maximum)
        {
            return value < minimum ? minimum : (value > maximum ? maximum : value);
        }

        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool Finite(Vector3 value)
        {
            return Finite(value.X) && Finite(value.Y) && Finite(value.Z);
        }

        private static bool Finite(Matrix value)
        {
            return Finite(value.M11) && Finite(value.M12) && Finite(value.M13) && Finite(value.M14) &&
                Finite(value.M21) && Finite(value.M22) && Finite(value.M23) && Finite(value.M24) &&
                Finite(value.M31) && Finite(value.M32) && Finite(value.M33) && Finite(value.M34) &&
                Finite(value.M41) && Finite(value.M42) && Finite(value.M43) && Finite(value.M44);
        }

        public static Matrix CameraRotation(Vector3 rotation)
        {
            return Matrix.CreateRotationY(rotation.Y) *
                Matrix.CreateRotationX(rotation.X) * Matrix.CreateRotationZ(rotation.Z);
        }

        // Neutral pose is bit-for-bit equivalent to the old
        // worldToOverlay * Translation(baseOffset) placement. Rotation occurs
        // around the genuine native hand socket, not the overlay midpoint.
        public static bool TryBuildHandCamera(Matrix worldToCamera, Vector3 handWorld,
            Vector3 baseOffset, ref NativeFirstPersonAnimationTransform transform,
            out Matrix handCamera)
        {
            handCamera = Matrix.Identity;
            if (!Finite(worldToCamera) || !Finite(handWorld) || !Finite(baseOffset) ||
                !Finite(transform.Translation) || !Finite(transform.Rotation))
                return false;
            float determinant = worldToCamera.Determinant();
            if (!Finite(determinant) || Math.Abs(determinant) < 0.00001f) return false;
            Vector3 socket = Vector3.Transform(handWorld, worldToCamera);
            if (!Finite(socket)) return false;
            handCamera = worldToCamera * Matrix.CreateTranslation(-socket) *
                CameraRotation(transform.Rotation) *
                Matrix.CreateTranslation(socket + baseOffset + transform.Translation);
            return Finite(handCamera);
        }

        // Neutral item pose preserves the old scale * itemWorld * handCamera
        // matrix and its original grip. Additional rotation is around that
        // grip; translation is camera-space after the hand transform.
        public static bool TryBuildItemVisual(Matrix itemWorld, Matrix handCamera,
            ref NativeFirstPersonAnimationTransform transform, float visualScale,
            out Matrix itemVisual)
        {
            itemVisual = Matrix.Identity;
            if (!Finite(itemWorld) || !Finite(handCamera) ||
                !Finite(transform.Translation) || !Finite(transform.Rotation) ||
                !Finite(visualScale) || visualScale <= 0f || visualScale > 4f)
                return false;
            Matrix itemToCamera = itemWorld * handCamera;
            Vector3 grip = Vector3.Transform(Vector3.Zero, itemToCamera);
            if (!Finite(grip)) return false;
            Matrix posedHandCamera = handCamera * Matrix.CreateTranslation(-grip) *
                CameraRotation(transform.Rotation) *
                Matrix.CreateTranslation(grip + transform.Translation);
            itemVisual = Matrix.CreateScale(visualScale) * itemWorld * posedHandCamera;
            return Finite(itemVisual);
        }
    }
}
