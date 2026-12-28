param([string]$root,[string]$work,[string]$csc2)
$src="$work/src"
$runtime=Get-Content "$src\RuntimeHooks.cs" -Encoding UTF8 -Raw
$hud=Get-Content "$src\ControlCard.cs" -Encoding UTF8 -Raw
$route=[regex]::Match($runtime,'(?ms)^        public static bool RouteShortcut\(.*?^        \}').Value
$recipe=[regex]::Match($runtime,'(?ms)^        private static bool sRecipeTurn;.*?^        \}').Value
$names=[regex]::Match($runtime,'(?ms)^        private static string RussianMagickName\(.*?^        public static string ReadyMagickName\(.*?^        \}').Value
$card=[regex]::Match($hud,'(?ms)^        private static Texture2D recipeCard;.*?^        \}').Value.Replace('Environment.TickCount','Now')
$layout=[regex]::Match($hud,'(?ms)^                            float fit = .*?^                            sprites.Draw\(row,new Rectangle\((.*?),rw,rh\),tint\);')
if(!$names -or !$recipe -or !$route -or !$card -or !$layout.Success){throw 'Missing UI or runtime method'}
$rect=$layout.Value.Replace('sprites.Draw(row,new Rectangle(','int[] xy = new int[] {').Replace(',rw,rh),tint);','}; x=xy[0];y=xy[1];width=rw;height=rh;')
$code=(Get-Content "$root/../r15_recipes/Probe.cs" -Encoding UTF8 -Raw)
$code=$code.Replace("using Magicka;","using Magicka; using Magicka.Localization;").Replace("namespace Magicka {","namespace Magicka { class StaticList<T>:System.Collections.Generic.List<T>{}")
$code=$code.Replace('class Avatar {','class Avatar { internal StaticList<Spell> SpellQueue=new StaticList<Spell>();')
$code=$code.Replace('enum CastType','class Spell {internal Elements Element;internal Spell(Elements e){Element=e;}} enum CastType')
$code=$code.Replace('class LanguageManager {','enum Language { eng,rus,deu,fra,hun,ita,pol,spa } class LanguageManager {internal Language CurrentLanguage;')
$code=$code.Replace('// INSERT_ROUTE',$route).Replace('// INSERT_RECIPE',$names+"`n"+$recipe+"`n internal static void ResetKey(){sReadyName=0;}").Replace('// INSERT_CARD',$card).Replace('// INSERT_LAYOUT',$rect)
$code=$code.Replace('    static void TestLabels(string path){',(Get-Content "$root/Prompt.inc" -Raw)+"`n    static void TestLabels(string path){")
$code=$code.Replace('int id=Int32.Parse(item[0]);','int id=Int32.Parse(item[0]); LanguageManager.Instance.CurrentLanguage=(Language)Enum.Parse(typeof(Language),item[2]);')
$code=$code.Replace('string expected=item[3]+','string label=(id>=24 && item[2]=="rus")?russian[id-24]:item[3]; string expected=label+')
$code=$code.Replace('maxWidth=Math.Max(maxWidth,texture.Width);','CheckPrompt(id,combo,label);maxWidth=Math.Max(maxWidth,texture.Width);')
$code | Set-Content "$work/Probe.cs" -Encoding UTF8
& $csc2 /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$work\Probe.exe" "$work\Probe.cs" "$src\SpellDial.cs"
if($LASTEXITCODE){throw 'Probe failed to compile'}
& "$work/Probe.exe" "$root/catalog.tsv"
if($LASTEXITCODE){throw 'Probe failed'}

