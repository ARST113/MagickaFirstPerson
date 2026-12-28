using System;
using System.Reflection;
public class Ids {
 public static void Main() {
    Type game=Assembly.LoadFrom("Magicka.exe").GetType("Magicka.Helper");
    foreach (string value in new string[] {"vlad appears","skip_vlad","nextscene","cutscene over","remove vlad","#tu_text_hint_bombers","trigger_exit","trigger_vlad"})
      Console.WriteLine("{0} {1}",value,game.GetMethod("GetHashCodeCustom",BindingFlags.Public | BindingFlags.Static,null,new Type[]{typeof(string)},null).Invoke(null,new object[]{value}));
 }
}
