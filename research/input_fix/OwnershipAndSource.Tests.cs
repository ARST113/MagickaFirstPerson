using System;
using MagickaFirstPerson;

internal static class OwnershipAndSourceTests
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    public static int Main()
    {
        Check(!LocomotionOwnership.NativeOwns(false,false,false,false,false,false), "ordinary WASD ownership");
        for (int i=0; i<6; i++)
        {
            bool[] flags=new bool[6]; flags[i]=true;
            Check(LocomotionOwnership.NativeOwns(flags[0],flags[1],flags[2],flags[3],flags[4],flags[5]),
                "native forced movement flag "+i);
        }
        string root=@"D:\MagickaPreview";
        Check(SceneEnclosureSource.Matches(root,"",@"Content\Levels\WizardCastle\wc_s1",
            "Content/Levels/WizardCastle/wc_s1.xnb"), "correct original model");
        Check(!SceneEnclosureSource.Matches(root,"",@"Content\Levels\WizardCastle\wc_s1",
            "Content/Levels/WizardCastle/wc_s2.xnb"), "swapped enclosure must be rejected");
        Check(SceneEnclosureSource.Matches(root,"Content",@"Levels\WizardCastle\wc_s1",
            "Content/Levels/WizardCastle/wc_s1.xnb"), "explicit content root");
        Check(!SceneEnclosureSource.Matches(root,"",null,"Content/Levels/WizardCastle/wc_s1.xnb"), "missing model fails closed");
        Console.WriteLine("PASS ownership/source: "+checks+" checks; forced states preserved, swapped models rejected");
        return 0;
    }
}
