    static readonly string[] russian = new string[]{ "Напалм","Портал","Притяжение","Праздничная плазма Проппа","Левитация","Цепная молния","Замешательство","Волна","Чары усиления","Струя возмездия","Амальгамеддон" };
    static void CheckPrompt(int id,Elements[] combo,string expected) {
        bool ru=LanguageManager.Instance.CurrentLanguage==Language.rus;
        int key=100+id;
        RuntimeHooks.sChantingMagick=true;
        RuntimeHooks.ResetKey();
        RuntimeHooks.WheelRecipe hint=RuntimeHooks.Recipe;
        Color tint;
        Check(!hint.MatchesPrompt(mage),"notice missing");
        Check(RuntimeHooks.ReadyMagickName(LanguageManager.Instance,key)==expected,"native name");
        mage.SpellQueue.Clear();
        foreach(Elements e in combo) {
            Check(!hint.MatchesPrompt(mage),"partial prefix "+id);
            mage.SpellQueue.Add(new Spell(e));
        }
        Check(hint.MatchesPrompt(mage)==ru,"same ready name and complete set "+id);
        hint.Ready=hint.MatchesPrompt(mage);
        Check((ControlCard.Get(out tint)==null)==ru,"mute only duplicate in RU");
        mage.SpellQueue[0]=new Spell(Elements.None);
        Check(!hint.MatchesPrompt(mage),"wrong slot");
        mage.SpellQueue[0]=new Spell(combo[0]);
        mage.SpellQueue.Add(new Spell(Elements.Fire));
        Check(!hint.MatchesPrompt(mage),"too many slots");
        mage.SpellQueue.RemoveAt(combo.Length);
        RuntimeHooks.ReadyMagickName(LanguageManager.Instance,id==1?102:101);
        Check(!hint.MatchesPrompt(mage),"other ready name");
        if(id==30) {
            mage.SpellQueue.RemoveAt(2);
            RuntimeHooks.ReadyMagickName(LanguageManager.Instance,121);
            Check(!hint.MatchesPrompt(mage),"Nullify (E3) is a prefix of Confuse (E3Q)");
            mage.SpellQueue.Add(new Spell(combo[2]));
        }
        RuntimeHooks.ResetKey();
        hint.Ready=hint.MatchesPrompt(mage);
        Check(ControlCard.Get(out tint)!=null && hint.Started==1000,"same row restored, timer unchanged");
        RuntimeHooks.sEnabled=false;
        Check(RuntimeHooks.ReadyMagickName(LanguageManager.Instance,key)==LanguageManager.Instance.translated,"F8 no substitution");
        RuntimeHooks.sEnabled=true;
        RuntimeHooks.sChantingMagick=false;
        mage.SpellQueue.Clear();
    }
