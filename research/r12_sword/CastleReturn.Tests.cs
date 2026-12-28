using System;
using MagickaFirstPerson;
using Magicka.Levels;
using Magicka.Network;

class CastleReturnTests
{
    static void Main()
    {
        int checks = 0, matched = 0;
        foreach (string scene in new string[] {"wc_s1","wc_s2","wc_s3"})
        foreach (string counter in new string[] {"tutorial_complete","generators"})
        foreach (string target in new string[] {"wc_s2","wc_s3"})
        foreach (string entry in new string[] {"back","start","backmove","exit"})
        foreach (bool spawn in new bool[] {false,true})
        foreach (NetworkState state in Enum.GetValues(typeof(NetworkState)))
        {
            bool expected = scene == "wc_s2" && target == scene && entry == "back" &&
                counter == "tutorial_complete" && spawn && state == NetworkState.Offline;
            bool result = RuntimeHooks.IsCastleReturn(scene,counter,new SpawnPoint(target,entry,spawn),state);
            if (result != expected) throw new Exception("Invalid transition "+scene+" "+target+" "+entry+" "+state);
            if (result) matched++;
            checks++;
        }
        if (matched != 1) throw new Exception("Wrong number of allowed returns");
        float yaw;
        Microsoft.Xna.Framework.Vector3 eye = new Microsoft.Xna.Framework.Vector3(2.093f,1.76f,-3.341f);
        if (!RuntimeHooks.HallLook(new SpawnPoint("wc_s2","back",true),eye,out yaw)
            || Math.Abs(yaw*180/Math.PI-28.37) > .3)
            throw new Exception("Return should face Shams");
        if (RuntimeHooks.HallLook(new SpawnPoint("wc_s2","backmove",true),eye,out yaw))
            throw new Exception("Checkpoint camera must remain free");
        eye = new Microsoft.Xna.Framework.Vector3(12.968f,1.76f,1.797f);
        if (!RuntimeHooks.HallLook(new SpawnPoint("wc_s2","start",true),eye,out yaw)
            || Math.Abs(yaw*180/Math.PI+32.95) > .3)
            throw new Exception("First visit should frame both speakers");
        Console.WriteLine("PASS castle return: {0} cases, one matching offline transition",checks);
    }
}
