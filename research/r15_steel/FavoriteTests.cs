using System;
using System.IO;
using MagickaFirstPerson;

internal static class FavoriteTests
{
    static int checks;
    static void Check(bool ok)
    {
        ++checks;
        if(!ok) throw new Exception("Favorite input invariant "+checks);
    }
    static void Main()
    {
        FavoriteKeys keys = new FavoriteKeys();
        int reachable=0;
        for (int p=1;p<=0xfffff;++p)
            if (SpellPreset.CanBuild(p)) ++reachable;
        Check(reachable==19877);
        foreach (int target in new int[]{0x5222,0x52222,0x59292,0x86599,0x655aa,0x526})
        {
            SpellPreset plan=new SpellPreset();
            Check(plan.Start(target));
            int actual=0;
            for(int tick=0;tick<140 && plan.Active;++tick)
            {
                if(plan.Next(actual,1f/60f,true,false)<0) continue;
                actual=plan.Expected;
                Check(actual>0 && actual<=0xfffff && plan.Confirm(actual));
            }
            Check(plan.Complete && actual==target);
        }
        keys.Poll(0,false,false,false,false,0,0);
        for(int i=0;i<5;++i)
        {
            for(int j=0;j<90;++j)
            {
                Check(!keys.Poll(1<<i,false,false,false,false,0,0));
                Check(keys.Request==(j==0 ? i : -1));
            }
            keys.Poll(0,false,false,false,false,0,0);
        }
        for(int a=0;a<4;a++)
        {
            int dx=new int[] {0,68,0,-68}[a], dy=new int[]{-68,0,68,0}[a];
            for(int held=32;held<=64;held*=2)
            for(int cancel=0;cancel<3;++cancel)
            {
                Check(keys.Poll(held,held==64,false,false,false,0,0) && keys.View==1);
                Check(keys.Poll(held,false,false,false,false,dx,dy) && keys.View==a+2);
                keys.Poll(held,false,cancel==1,cancel==2,false,0,0);
                Check(keys.Poll(0,false,false,false,false,0,0));
                Check(!keys.Store && keys.Request==(cancel==0 ? a : -1));
                Check(!keys.Poll(0,false,false,false,false,0,0) && keys.Request==-1);
            }
            Check(keys.Poll(32,false,false,false,true,0,0) && keys.View==9);
            Check(keys.Poll(32|(1<<a),false,false,false,true,dx,dy));
            Check(keys.Store && keys.Request==a);
            Check(keys.Poll(0,false,false,false,true,0,0) && !keys.Store && keys.Request==-1);
            Check(!keys.Poll(0,false,false,false,true,0,0));
        }
        keys.Reset();
        for(int j=0;j<60;++j)
        {
            Check(!keys.Poll(65,true,false,false,false,1,1));
            Check(keys.Request==-1);
        }
        string temp=Path.Combine(Path.GetTempPath(),"mag-fav-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            FavoriteBook book=new FavoriteBook(temp);
            book.Last=book.Slots[0];
            Check(book.Last==0x86599);
            int[] targets=book.Slots;
            for(int i=0;i<4;i++)
            {
                Check(SpellPreset.CanBuild(targets[i]));
                Check(book.Record(i,targets[3-i]));
                Check(new FavoriteBook(temp).Slots[i]==targets[3-i]);
                Check(!book.Record(i,0));
            }
            Check(!book.Record(-1,1) && !book.Record(4,1));
            string file=Path.Combine(temp,"FirstPersonFavorites.ini");
            File.WriteAllText(file,"T=FFFFF\r\nY=00001\r\nH=00000\r\nB=86599");
            FavoriteBook fresh=new FavoriteBook(temp);
            Check(fresh.Slots[0]==targets[0] && fresh.Slots[1]==1 && fresh.Slots[2]==targets[2]);
        }
        finally
        {
            File.Delete(Path.Combine(temp,"FirstPersonFavorites.ini"));
            Directory.Delete(temp);
        }
        Console.WriteLine("PASS favorite keys, gestures, cancellation, persistence: "+checks+" checks");
    }
}
