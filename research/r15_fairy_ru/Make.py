from pathlib import Path
import subprocess,difflib
D=Path(__file__).parent
M=D.parents[1]
def patch(file,a,b,extra=None):
 ref=D/('base-'+Path(file).name)
 target=D/'FirstPersonMod'/file
 if not ref.is_file():ref.write_bytes((M/file).read_bytes())
 target.parent.mkdir(exist_ok=True,parents=True)
 target.write_bytes(ref.read_bytes())
 t=ref.read_text('utf-8-sig')
 assert t.count(a)==1
 u=t.replace(a,b+a)
 if extra:
  x,y=extra;assert u.count(x)==1
  u=u.replace(x,y+x)
 return ''.join(difflib.unified_diff(t.splitlines(True),u.splitlines(True),'a/FirstPersonMod/'+file,'b/FirstPersonMod/'+file))
runtime='''        // The Russian stock table repeats the English fairy lines. Localize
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

'''
patcher='''    private static MethodDefinition FairyBox(AssemblyDefinition game)
    {
        return game.MainModule.GetType("Magicka.Graphics.TextBox").Methods.Single(m =>
            m.Name == "Initialize" && m.Parameters.Count == 7 &&
            m.Parameters[5].ParameterType.FullName == "System.Int32");
    }

    private static void InstallFairyCaption(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var box = FairyBox(game);
        EnsureUnmodified(box);
        box.Body.SimplifyMacros();
        var body = box.Body.Instructions;
        var line = body.Single(i => AimCall(i,"Magicka.Localization.LanguageManager","ParseReferences")).Next;
        var name = body.Single(i => AimCall(i,"PolygonHead.Text","SetText") &&
            AimField(i.Previous.Previous,OpCodes.Ldfld,"mOwnerName"));
        if (!AimField(line,OpCodes.Stfld,"mString") ||
            ((MethodReference)name.Operand).FullName != "System.Void PolygonHead.Text::SetText(System.String)")
            throw new InvalidOperationException("Unexpected fairy dialogue layout");
        var il = box.Body.GetILProcessor();
        var hook = game.MainModule.ImportReference(GetHook(mod,"FairyCaption",2));
        foreach (var target in new[]{line,name})
        {
            il.InsertBefore(target,il.Create(OpCodes.Ldarg,box.Parameters[5]));
            il.InsertBefore(target,il.Create(OpCodes.Call,hook));
        }
        box.Body.OptimizeMacros();
    }

'''
diff=patch('src/RuntimeHooks.cs','        // The game thread publishes a caption only after the native wheel',runtime)
diff+=patch('tools/PatchMagicka.cs','    private static void InstallLocalDialog(AssemblyDefinition game, AssemblyDefinition mod)',patcher,('        InstallLocalDialog(original,mod);','        InstallFairyCaption(original,mod);\n'))
key='                VerifyAim(verified,"Magicka.Graphics.TextBox","Update",3,"PositionLocalDialog",1);'
p=(D/'base-PatchMagicka.cs').read_text('utf-8-sig')
q=p.replace('    private static void InstallLocalDialog(',patcher+'    private static void InstallLocalDialog(').replace('        InstallLocalDialog(original,mod);','        InstallFairyCaption(original,mod);\n                InstallLocalDialog(original,mod);')
assert q.count(key)==1
v=q.replace(key,'''                if (FairyBox(verified).Body.Instructions.Count(i =>
                    AimCall(i,"MagickaFirstPerson.RuntimeHooks","FairyCaption")) != 2)
                    throw new InvalidOperationException("Missing fairy caption hooks");
'''+key)
file='FirstPersonMod/tools/PatchMagicka.cs'
diff=diff.split('--- a/'+file)[0]+''.join(difflib.unified_diff(p.splitlines(True),v.splitlines(True),'a/'+file,'b/'+file))
(D/'Fairy.diff').write_text(diff,encoding='utf8',newline='\n')
subprocess.run(['git','apply','--whitespace=error-all','Fairy.diff'],cwd=D,check=True)
assert (D/file).read_text('utf-8-sig')==v
(D/'Hook.inc').write_text(runtime,encoding='utf-8-sig')


