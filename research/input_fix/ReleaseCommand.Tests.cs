using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using MagickaFirstPerson;

internal static class ReleaseCommandTests
{
    public static int Main()
    {
        Type runtime=typeof(RuntimeHooks);
        BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        FieldInfo movement=runtime.GetField("sAuthorityMovement",flags);
        FieldInfo body=runtime.GetField("sAuthorityBody",flags);
        movement.SetValue(null,new Vector3(1,0,1));
        object oldBody=new object(); body.SetValue(null,oldBody);
        // Losing the avatar must not leave the previous walk command behind.
        runtime.GetMethod("StopMovement",flags).Invoke(null,new object[]{null});
        if ((Vector3)movement.GetValue(null)!=Vector3.Zero)
            throw new Exception("Stop retained previous movement authority");
        if (RuntimeHooks.FilterBodyMovement(oldBody,Vector3.Zero)!=Vector3.Zero)
            throw new Exception("Stop was replaced by previous WASD");
        Console.WriteLine("PASS release: previous WASD cannot override stop after losing player/focus");
        return 0;
    }
}
