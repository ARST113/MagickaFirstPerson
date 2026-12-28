using System;
namespace Magicka.Localization {
 public enum Language { rus, eng, fra, ger }
 public class LanguageManager { public static LanguageManager Instance=new LanguageManager(); public Language CurrentLanguage; }
}
namespace MagickaFirstPerson {
 public static class RuntimeHooks {
  public static bool sEnabled,sRemapped,sRenderActive;
  public static string sSpellProfile;
  public static bool RenderActive { get { return sEnabled && sRenderActive; } }
  internal static bool DialProfile { get { return sSpellProfile == "fps_dial"; } }
        // The Russian stock table repeats the English fairy lines. Localize
        // only at display time, after the cached dialogue has been resolved.
        public static string FairyCaption(string text, int owner)
        {
            const int fairy = -796855018; // Helper.GetHashCodeCustom("#ent_fairy")
            if (owner != fairy || String.IsNullOrEmpty(text) || !RenderActive ||
                !sRemapped || !DialProfile ||
                Magicka.Localization.LanguageManager.Instance.CurrentLanguage != Magicka.Localization.Language.rus)
                return text;
            switch (text.Trim())
            {
                case "Fairy": return "Фея";
                case "Hey!": return "Эй!";
                case "Heya!": return "Привет!";
                case "Listn'!": return "Слушай!";
                case "Hey! Listn'!": return "Эй, послушай!";
                case "Maybe you can cast spells on enemies?": return "Может, колданёшь по врагам?";
                case "If you die, I will hate you!": return "Если умрёшь, я тебя возненавижу!";
                case "I think there's something going on!": return "Кажется, что-то происходит!";
                case "You should look for ways to complete this level!": return "Поищи способ пройти этот уровень!";
                case "Explore the level! You never know what you might find!": return "Осмотрись! Вдруг найдёшь что-нибудь?";
                default: return text;
            }
        }


  public static void Main(){
   int n=0,passed=0;
   foreach(string row in System.IO.File.ReadAllLines("lines.tsv")){
    string[] fields=row.Split('\t');
    foreach(string profile in new string[]{"default","fps","fps_5button","fps_dial",null})
    foreach(int owner in new int[]{0,-796855018,-796855017})
    foreach(Magicka.Localization.Language lang in Enum.GetValues(typeof(Magicka.Localization.Language)))
    for(int flags=0;flags<8;flags++){
     sEnabled=(flags&1)!=0; sRemapped=(flags&2)!=0; sRenderActive=(flags&4)!=0;
     sSpellProfile=profile;
     Magicka.Localization.LanguageManager.Instance.CurrentLanguage=lang;
     bool ok=owner==-796855018&&lang==Magicka.Localization.Language.rus&&profile=="fps_dial"&&flags==7;
     if(ok)passed++;
     if(FairyCaption(fields[1],owner)!=(ok?fields[2]:fields[1]))throw new Exception(row);
     if(FairyCaption(fields[2],owner)!=fields[2])throw new Exception("custom text");
     foreach(string t in new string[]{null,"","new custom caption","Hey, stranger!","Yo, pay attention!","QERF G V LMB RMB"}){
      if(FairyCaption(t,owner)!=t)throw new Exception("unexpected replacement");
     }
     n++;
    }
   }
   Console.WriteLine("PASS: {0} caption cases, {1} intended replacements. Custom text, other profiles and languages, F8 and unavailable inputs unchanged.",n,passed);
  }
 }
}
