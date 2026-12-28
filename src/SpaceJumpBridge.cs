// Standalone research helper for Magicka 1 / XNA 3.1.
// No Magicka.exe modification; no compile-time dependency on the game/XNA.
// Intended to be called once per player update on the GAME/PHYSICS thread.
using System;
using System.Reflection;

namespace MagickaFirstPerson
{
    /// <summary>
    /// Physical jump via CharacterBody.AddJump, completed by the dedicated
    /// FPS jump state. Player robes may lack native NPC landing clips.
    /// Never invokes this path in network games.
    /// </summary>
    public sealed class SpaceJumpBridge
    {
        const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        bool _wasSpaceDown;
        float _cooldown;

        // g = 2 * 9.82 (Magicka.Physics.PhysicsManager.CreateSimulator).
        // 6.25^2/(2*g) = 0.994 m ideal apex, before collisions/other forces.
        public float VerticalImpulse = 6.25f;
        public float CooldownSeconds = 0.30f;
        public float CooldownRemaining { get { return _cooldown; } }

        /// <param name="character">Current local Magicka.GameLogic.Entities.Avatar instance.</param>
        /// <param name="spaceDown">Current physical Space key state, refreshed every frame.</param>
        /// <param name="firstPersonEnabled">Only true when the mod owns FPS controls.</param>
        /// <param name="gameplayInputAllowed">False for menus, cutscenes, chat, pause, locked input.</param>
        /// <param name="deltaSeconds">Simulation frame duration, not wall-clock time.</param>
        /// <returns>True only when native AddJump accepts the impulse.</returns>
        public bool Update(object character, bool spaceDown, bool firstPersonEnabled,
            bool gameplayInputAllowed, float deltaSeconds)
        {
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds < 0f)
                return false;

            _cooldown = Math.Max(0f, _cooldown - deltaSeconds);
            bool pressed = spaceDown && !_wasSpaceDown;
            _wasSpaceDown = spaceDown;
            if (!pressed || !firstPersonEnabled || !gameplayInputAllowed || _cooldown > 0f ||
                character == null || !FinitePositive(VerticalImpulse) ||
                !FiniteNonnegative(CooldownSeconds))
                return false;

            Type characterType = character.GetType();
            if (!IsGameOffline(characterType.Assembly))
                return false;

            PropertyInfo dead = FindProperty(characterType, "Dead");
            PropertyInfo entangled = FindProperty(characterType, "IsEntangled");
            PropertyInfo levitating = FindProperty(characterType, "IsLevitating");
            PropertyInfo characterBody = FindProperty(characterType, "CharacterBody");
            PropertyInfo currentState = FindProperty(characterType, "CurrentState");
            MethodInfo changeState = FindMethod(characterType, "ChangeState", 1);
            if (dead == null || entangled == null || levitating == null || characterBody == null ||
                currentState == null || changeState == null)
                return false;
            if (dead.PropertyType != typeof(bool) || entangled.PropertyType != typeof(bool) ||
                levitating.PropertyType != typeof(bool))
                return false;
            if (ReadBool(dead, character) || ReadBool(entangled, character) ||
                ReadBool(levitating, character))
                return false;

            object state = currentState.GetValue(character, null);
            if (state == null || (state.GetType().Name != "IdleState" && state.GetType().Name != "MoveState"))
                return false;
            object body = characterBody.GetValue(character, null);
            if (body == null)
                return false;

            Type bodyType = body.GetType();
            PropertyInfo ground = FindProperty(bodyType, "IsTouchingGround");
            PropertyInfo jumping = FindProperty(bodyType, "IsJumping");
            PropertyInfo leaving = FindProperty(bodyType, "IsLeavingGround");
            PropertyInfo flying = FindProperty(bodyType, "IsFlying");
            PropertyInfo allowMove = FindProperty(bodyType, "AllowMove");
            PropertyInfo velocity = FindProperty(bodyType, "Velocity");
            MethodInfo addJump = FindMethod(bodyType, "AddJump", 1);
            if (ground == null || jumping == null || leaving == null || flying == null ||
                allowMove == null || velocity == null || addJump == null ||
                ground.PropertyType != typeof(bool) || jumping.PropertyType != typeof(bool) ||
                leaving.PropertyType != typeof(bool) || flying.PropertyType != typeof(bool) ||
                allowMove.PropertyType != typeof(bool) ||
                !ReadBool(ground, body) || ReadBool(jumping, body) ||
                ReadBool(leaving, body) || ReadBool(flying, body) || !ReadBool(allowMove, body))
                return false;

            ParameterInfo[] parameters = addJump.GetParameters();
            Type vectorType = parameters[0].ParameterType;
            ConstructorInfo vectorCtor = vectorType.GetConstructor(new Type[] { typeof(float), typeof(float), typeof(float) });
            FieldInfo xField = vectorType.GetField("X", BindingFlags.Instance | BindingFlags.Public);
            FieldInfo zField = vectorType.GetField("Z", BindingFlags.Instance | BindingFlags.Public);
            if (vectorCtor == null || velocity.PropertyType != vectorType ||
                xField == null || zField == null || xField.FieldType != typeof(float) ||
                zField.FieldType != typeof(float))
                return false;
            Type fpsJumpType = typeof(SpaceJumpBridge).Assembly.GetType("MagickaFirstPerson.FirstPersonJumpState", false);
            PropertyInfo instance = fpsJumpType == null ? null : fpsJumpType.GetProperty("Instance", StaticFlags);
            if (instance == null || !changeState.GetParameters()[0].ParameterType.IsAssignableFrom(fpsJumpType))
                return false;
            object nextState = instance.GetValue(null, null);
            if (nextState == null) return false;

            // Native AddJump zeros Body.Velocity: restore X/Z inertia as part of the
            // jump impulse so starting a jump while walking retains momentum.
            object oldVelocity = velocity.GetValue(body, null);
            float vx = (float)xField.GetValue(oldVelocity);
            float vz = (float)zField.GetValue(oldVelocity);
            if (float.IsNaN(vx) || float.IsInfinity(vx) || float.IsNaN(vz) || float.IsInfinity(vz))
                return false;
            object impulse = vectorCtor.Invoke(new object[] { vx, VerticalImpulse, vz });
            addJump.Invoke(body, new object[] { impulse });
            if (!ReadBool(jumping, body))
                return false;

            // BaseState.UpdateActions automatically routes IsJumping into native
            // JumpState. Own this one hop explicitly so its touchdown cannot
            // enter animation-locked LandState. AddJump must run first because
            // state entry disables movement during flight.
            changeState.Invoke(character, new object[] { nextState });
            _cooldown = CooldownSeconds;
            return true;
        }

        public void Reset()
        {
            _wasSpaceDown = false;
            _cooldown = 0f;
        }

        static bool FinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        static bool FiniteNonnegative(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }

        static bool ReadBool(PropertyInfo property, object owner)
        {
            return property.PropertyType == typeof(bool) && (bool)property.GetValue(owner, null);
        }

        static PropertyInfo FindProperty(Type type, string name)
        {
            while (type != null)
            {
                PropertyInfo property = type.GetProperty(name, InstanceFlags);
                if (property != null)
                    return property;
                type = type.BaseType;
            }
            return null;
        }

        static MethodInfo FindMethod(Type type, string name, int parameterCount)
        {
            while (type != null)
            {
                foreach (MethodInfo method in type.GetMethods(InstanceFlags))
                    if (method.Name == name && method.GetParameters().Length == parameterCount)
                        return method;
                type = type.BaseType;
            }
            return null;
        }

        static bool IsGameOffline(Assembly gameAssembly)
        {
            Type managerType = gameAssembly.GetType("Magicka.Network.NetworkManager", false);
            if (managerType == null)
                return false;
            PropertyInfo instance = managerType.GetProperty("Instance", StaticFlags);
            if (instance == null)
                return false;
            object manager = instance.GetValue(null, null);
            if (manager == null)
                return false;
            PropertyInfo state = FindProperty(manager.GetType(), "State");
            if (state == null)
                return false;
            object mode = state.GetValue(manager, null);
            return mode != null && string.Equals(mode.ToString(), "Offline", StringComparison.Ordinal);
        }
    }
}

