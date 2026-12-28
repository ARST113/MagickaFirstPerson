// RuntimeHooks.StopMovement (actual code extracted by VerifyMotion.ps1)
// and its previous behavior against small doubles for the native classes.
using System;
using Microsoft.Xna.Framework;
using Magicka.GameLogic.Entities;

namespace Magicka.GameLogic.Entities
{
    internal class Character
    {
        private Body body = new Body();
        internal Body CharacterBody { get { return body; } }
    }
    internal class Avatar : Character
    {
        public bool IsInAEvent;
        public int stops;
        public void MouseMoveStop() { stops++; }
        public void UpdateMouseDirection(Vector2 v, bool move)
        {
            if (!IsInAEvent) CharacterBody.Movement = Vector3.Zero;
        }
    }
    internal class Body
    {
        public int writes;
        private Vector3 movement;
        public Vector3 Movement
        {
            get { return movement; }
            set { movement = value; writes++; }
        }
    }
}

static partial class MotionTests
{
    static Vector3 sAuthorityMovement;
    static object sAuthorityBody;
    static Vector3 command = new Vector3(.75103396f,0f,.49593142f);

    static void Check(bool yes, string message)
    {
        if (!yes) throw new Exception(message);
        Console.WriteLine("OK - " + message);
    }

    private static int CountArrivingCommands(Avatar a, bool original)
    {
        int accepted = 0;
        for (int i = 0; i < 120; i++)
        {
            // End of UpdateEntitiesA: AIStateMove supplies a new command.
            a.CharacterBody.Movement = command;
            sAuthorityBody = a.CharacterBody;
            sAuthorityMovement = new Vector3(1f, 0f, 0f);
            // HandleInput before the next physics update.
            if (original) BeforeFix(a); else StopMovement(a);
            if (a.CharacterBody.Movement == command) accepted++;
        }
        return accepted;
    }

    public static void Main()
    {
        Avatar a = new Avatar();
        a.IsInAEvent = true;
        Check(CountArrivingCommands(a, true) == 0, "R13e baseline interrupts all 120 scripted commands");
        a.stops = a.CharacterBody.writes = 0;
        Check(CountArrivingCommands(a, false) == 120, "patched guard preserves 120/120 scripted commands");
        Check(a.stops == 0 && a.CharacterBody.writes == 120, "no native writes or mouse stops added while script owns movement");
        Check(sAuthorityMovement == Vector3.Zero && sAuthorityBody == null, "FPS command and ownership released");
        a.IsInAEvent = false;
        StopMovement(a);
        Check(a.stops == 1 && a.CharacterBody.Movement == Vector3.Zero, "ordinary stop after event");
        sAuthorityMovement = command;
        StopMovement(null);
        Check(sAuthorityMovement == Vector3.Zero, "no avatar during scene teardown");
    }
}
