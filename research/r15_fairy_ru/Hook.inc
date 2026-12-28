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

