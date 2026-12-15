using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// English / Arabic for the screen text and the voice.
// - The trainee picks the language on the start panel (button in the top-right corner). The choice is remembered.
// - Every message goes through Lang.Show(), which translates it and shapes the Arabic letters
//   (TextMeshPro does not join Arabic letters by itself) and lays the text out right-to-left.
// - The Arabic font (Noto Sans Arabic, OFL licence) is loaded from Resources/Fonts at runtime.
// The AI instructor panel stays in English (the small local model is weak in Arabic).
public static class Lang
{
    // Every launch starts in English (a new trainee each time). The choice is kept only when Restart
    // reloads the scene during the same session.
    public static bool Arabic { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnLaunch() { Arabic = false; }   // also when Play starts again in the editor

    public static void SetArabic(bool on) { Arabic = on; }

    // ---------- Showing text ----------
    static readonly Dictionary<TMP_Text, TextAlignmentOptions> originalAlign = new Dictionary<TMP_Text, TextAlignmentOptions>();
    static readonly Dictionary<TMP_Text, float> originalLineSpacing = new Dictionary<TMP_Text, float>();
    // Original size settings, so Arabic (taller letters) can shrink to fit its box and English goes back to normal.
    static readonly Dictionary<TMP_Text, (bool auto, float size, float min, float max)> originalSize =
        new Dictionary<TMP_Text, (bool, float, float, float)>();
    const float ArabicLineTighten = -5f;   // small extra pull; the font's own line height is reduced in TightenLines()

    public static void Show(TMP_Text t, string english)
    {
        if (t == null) return;
        if (!originalAlign.ContainsKey(t)) originalAlign[t] = t.alignment;
        if (!originalLineSpacing.ContainsKey(t)) originalLineSpacing[t] = t.lineSpacing;
        if (!originalSize.ContainsKey(t)) originalSize[t] = (t.enableAutoSizing, t.fontSize, t.fontSizeMin, t.fontSizeMax);
        if (Arabic)
        {
            // Shrink to fit the box instead of spilling over (the report under Restart, the red warning box, signs).
            var o = originalSize[t];
            float max = o.auto ? o.max : o.size;
            t.enableAutoSizing = true;
            t.fontSizeMax = max;
            t.fontSizeMin = Mathf.Min(o.auto ? o.min : max, max * 0.55f);
            AddArabicFont(t);
            t.isRightToLeftText = true;
            t.alignment = Mirror(originalAlign[t]);
            t.lineSpacing = originalLineSpacing[t] + ArabicLineTighten;
            t.text = ArabicShaper.Shape(T(english));
        }
        else
        {
            t.isRightToLeftText = false;
            t.alignment = originalAlign[t];
            t.lineSpacing = originalLineSpacing[t];
            var o = originalSize[t];
            t.enableAutoSizing = o.auto;
            t.fontSizeMin = o.min;
            t.fontSizeMax = o.max;
            t.fontSize = o.size;
            t.text = english;
        }
    }

    // Always Arabic, whatever the current language (the "العربية" button label).
    public static void ShowArabicText(TMP_Text t, string arabic)
    {
        if (t == null) return;
        AddArabicFont(t);
        t.isRightToLeftText = true;
        t.text = ArabicShaper.Shape(arabic);
    }

    static TextAlignmentOptions Mirror(TextAlignmentOptions a)
    {
        string n = a.ToString();
        if (!n.Contains("Left")) return a;
        return (TextAlignmentOptions)System.Enum.Parse(typeof(TextAlignmentOptions), n.Replace("Left", "Right"));
    }

    // ---------- Arabic font ----------
    static TMP_FontAsset arabicFont;
    static bool fontTried;

    static void AddArabicFont(TMP_Text t)
    {
        if (!fontTried)
        {
            fontTried = true;
            arabicFont = Resources.Load<TMP_FontAsset>("Fonts/NotoSansArabic-Regular SDF");   // made in the editor
            if (arabicFont == null)
            {
                var font = Resources.Load<Font>("Fonts/NotoSansArabic-Regular");
                if (font != null) arabicFont = TMP_FontAsset.CreateFontAsset(font);
            }
            if (arabicFont != null) TightenLines(arabicFont);
            if (arabicFont == null) Debug.LogWarning("Lang: Arabic font not found in Resources/Fonts.");
            else if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(arabicFont))
                TMP_Settings.fallbackFontAssets.Add(arabicFont);
        }
        if (arabicFont == null || t.font == null || t.font == arabicFont) return;
        if (t.font.fallbackFontAssetTable == null) t.font.fallbackFontAssetTable = new List<TMP_FontAsset>();
        if (!t.font.fallbackFontAssetTable.Contains(arabicFont)) t.font.fallbackFontAssetTable.Add(arabicFont);
    }

    // Noto Sans Arabic reserves about 2.1 em per line (room for stacked vowel marks, which we strip).
    // That made Arabic text shrink to half size in the report. Use about 1.5 em instead.
    static void TightenLines(TMP_FontAsset fa)
    {
        try
        {
            var fi = fa.faceInfo;
            float pt = fi.pointSize > 0 ? fi.pointSize : 90f;
            fi.ascentLine = pt * 1.05f;
            fi.descentLine = -pt * 0.45f;
            fi.lineHeight = pt * 1.5f;
            fa.faceInfo = fi;
        }
        catch (System.Exception e) { Debug.LogWarning("Lang: could not adjust Arabic line height: " + e.Message); }
    }

    // ---------- Translation ----------
    // Translates a message. Several lines (the report) are translated one by one.
    public static string T(string en)
    {
        if (string.IsNullOrEmpty(en)) return en;
        if (en.Contains("\n"))
        {
            var lines = en.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = TLine(lines[i]);
            return string.Join("\n", lines);
        }
        return TLine(en);
    }

    static string TLine(string en)
    {
        string key = en.Trim();
        if (key.Length == 0) return en;
        if (AR.TryGetValue(key, out var ar)) return ar;
        foreach (var rule in Rules)
        {
            var m = rule.Key.Match(key);
            if (m.Success) return rule.Value(m);
        }
        return en;   // not translated: shown in English
    }

    static string Type(string t)
    {
        switch (t)
        {
            case "CO2": return "CO2";
            case "DryPowder": return "البودرة";
            case "Water": return "الماء";
            default: return "—";
        }
    }

    static readonly Dictionary<string, string> AR = new Dictionary<string, string>
    {
        // Steps
        ["Step 1 of 5: Inspection"] = "الخطوة 1 من 5: الفحص",
        ["Step 2 of 5: Raise the alarm"] = "الخطوة 2 من 5: أطلق الإنذار",
        ["Step 3 of 5: Choose"] = "الخطوة 3 من 5: اختر الطفاية",
        ["Step 4 of 5: PASS"] = "الخطوة 4 من 5: طريقة PASS",
        ["Step 5 of 5: Evacuate"] = "الخطوة 5 من 5: الإخلاء",
        ["Fire! The kettle overheated and the papers piled next to it caught fire. Point at the red FIRE ALARM button near Exit A and press Grip."] =
            "حريق! الغلاية سخنت كثيرًا واشتعلت الأوراق بجانبها. أشِر إلى زر إنذار الحريق الأحمر بجانب المخرج A واضغط الزر الجانبي.",
        ["Fire! The overloaded power strip overheated and caught fire. Point at the red FIRE ALARM button near Exit A and press Grip."] =
            "حريق! المشترك الكهربائي المحمّل فوق طاقته سخن واشتعل. أشِر إلى زر إنذار الحريق الأحمر بجانب المخرج A واضغط الزر الجانبي.",
        ["The fire is small and Exit A is behind you. Grab the right extinguisher for an electrical fire."] =
            "الحريق صغير والمخرج A خلفك. امسك الطفاية المناسبة لحريق كهربائي.",
        ["Squeeze the Trigger once to pull the pin. Aim at the base. Squeeze the Trigger again to spray. Sweep side to side."] =
            "اضغط الزناد مرة لسحب المسمار. صوّب على قاعدة النار. اضغط الزناد مرة أخرى للرش. حرّك يمينًا ويسارًا.",
        ["Leave by the nearest safe exit and go to the ASSEMBLY POINT. Stay low under smoke. If it is safe, help others get out too, but never put yourself in danger."] =
            "اخرج من أقرب مخرج آمن واذهب إلى نقطة التجمع. ابقَ منخفضًا تحت الدخان. إذا كان ذلك آمنًا، ساعد الآخرين على الخروج، ولا تعرّض نفسك للخطر.",

        // Hazards (from the scene)
        ["Boxes in front of an exit slow down evacuation. Exits and corridors must always stay clear."] =
            "الصناديق أمام المخرج تبطئ الإخلاء. يجب أن تبقى المخارج والممرات خالية دائمًا.",
        ["Too many plugs can overheat and start an electrical fire. Use one plug per socket and never chain power strips."] =
            "كثرة القوابس قد تسبب سخونة وحريقًا كهربائيًا. استخدم قابسًا واحدًا لكل مقبس ولا توصل المشتركات ببعضها.",
        ["Kettles give off heat and steam and use a lot of power. Keep them away from paper and water away from sockets, and do not leave them unattended."] =
            "الغلاية تُصدر حرارة وبخارًا وتستهلك كهرباء كثيرة. أبعدها عن الأوراق، وأبعد الماء عن المقابس، ولا تتركها دون مراقبة.",

        // Feedback
        ["Good. Raising the alarm first warns everyone in the building."] = "أحسنت. إطلاق الإنذار أولًا ينبّه كل من في المبنى.",
        ["Raise the alarm first! Press the red FIRE ALARM button."] = "أطلق الإنذار أولًا! اضغط زر إنذار الحريق الأحمر.",
        ["Correct. CO2 is the best choice for electrical fires and leaves no residue. Do not hold the horn, it gets very cold."] =
            "صحيح. طفاية CO2 هي الأفضل للحرائق الكهربائية ولا تترك أثرًا. لا تمسك البوق، فهو يصبح باردًا جدًا.",
        ["This works on electrical fires, but the powder makes it hard to see and damages computers. CO2 is better here."] =
            "تنفع مع الحرائق الكهربائية، لكن البودرة تحجب الرؤية وتتلف الأجهزة. طفاية CO2 أفضل هنا.",
        ["Wrong! Water conducts electricity. Never use water on an electrical fire. Put it down and pick another one."] =
            "خطأ! الماء يوصل الكهرباء. لا تستخدم الماء على حريق كهربائي أبدًا. ضعها واختر طفاية أخرى.",
        ["The fire is out. Well done!"] = "انطفأ الحريق. أحسنت!",
        ["The extinguishers are empty and the fire is still burning. Stop fighting it and evacuate now!"] =
            "الطفايات فارغة والحريق ما زال مشتعلًا. توقّف عن المكافحة واخرج الآن!",
        ["The fire is too big. Stop fighting it and evacuate now!"] = "الحريق كبير. توقّف عن المكافحة واخرج الآن!",
        ["Smoke is blocking this exit. Stay low and use Exit A."] = "الدخان يسدّ هذا المخرج. ابقَ منخفضًا واستخدم المخرج A.",
        ["<b>WARNING!</b>"] = "<b>تحذير!</b>",
        ["<b>FIRE!</b>"] = "<b>حريق!</b>",

        // Hints
        ["Pin pulled. Aim at the base of the fire and hold the Trigger."] = "سُحب المسمار. صوّب على قاعدة النار واضغط الزناد باستمرار.",
        ["Pin pulled! Squeeze the Trigger again to spray at the base of the fire."] = "سُحب المسمار! اضغط الزناد مرة أخرى للرش على قاعدة النار.",
        ["Empty! If the fire is still small, grab another suitable extinguisher. If not, evacuate now."] =
            "فارغة! إذا كان الحريق ما زال صغيرًا فامسك طفاية مناسبة أخرى، وإلا فاخرج الآن.",
        ["Use the fire alarm only when there is a fire."] = "استخدم إنذار الحريق فقط عند وجود حريق.",
        ["Water on an electrical fire makes it worse and can shock you!"] = "الماء على حريق كهربائي يزيده سوءًا وقد يصعقك!",
        ["Aim lower, at the base of the fire."] = "صوّب أخفض، على قاعدة النار.",
        ["Check under the desks, near the kettle, and in front of the exits."] = "افحص تحت المكاتب، وقرب الغلاية، وأمام المخارج.",
        ["The red FIRE ALARM button is on the wall near Exit A."] = "زر إنذار الحريق الأحمر على الجدار بجانب المخرج A.",
        ["This is an electrical fire. Read the labels: which one is safe for electricity?"] = "هذا حريق كهربائي. اقرأ الملصقات: أيّها آمنة مع الكهرباء؟",
        ["Squeeze the Trigger once to pull the pin, then aim at the bottom of the fire and sweep. If it runs out and the fire is still small, grab another suitable extinguisher; if not, evacuate."] =
            "اضغط الزناد مرة لسحب المسمار، ثم صوّب على أسفل النار وحرّك يمينًا ويسارًا. إذا فرغت والحريق ما زال صغيرًا فامسك طفاية مناسبة أخرى، وإلا فاخرج.",
        ["Follow the green EXIT signs to Exit A and walk to the ASSEMBLY POINT."] = "اتبع لافتات EXIT الخضراء إلى المخرج A وامشِ إلى نقطة التجمع.",

        // Smoke and evacuation (FireDrillExtras)
        ["Good job staying low! The air is cleaner near the floor. Now keep low and get out through Exit A."] =
            "أحسنت بالبقاء منخفضًا! الهواء أنظف قرب الأرض. ابقَ منخفضًا واخرج من المخرج A.",
        ["Exit B is blocked: DO NOT USE it. Leave through Exit A and stay low under the smoke."] =
            "المخرج B مسدود: لا تستخدمه. اخرج من المخرج A وابقَ منخفضًا تحت الدخان.",
        ["Exit B is blocked: DO NOT USE it. Turn around and leave through Exit A."] = "المخرج B مسدود: لا تستخدمه. ارجع واخرج من المخرج A.",
        ["Smoke is filling the room. Get out NOW through Exit A!"] = "الدخان يملأ الغرفة. اخرج الآن من المخرج A!",
        ["The smoke is getting thick. Stay low and leave now, or you could pass out!"] = "الدخان يزداد كثافة. ابقَ منخفضًا واخرج الآن، وإلا قد تفقد الوعي!",
        ["DANGER! You stayed too long. Smoke this thick can kill you in minutes. GET OUT NOW through Exit A!"] =
            "خطر! بقيت وقتًا طويلًا. هذا الدخان الكثيف قد يقتلك خلال دقائق. اخرج الآن من المخرج A!",
        ["You are still in the smoke! Smoke can kill you in minutes. Stay low and GET OUT through Exit A!"] =
            "ما زلت داخل الدخان! الدخان قد يقتل خلال دقائق. ابقَ منخفضًا واخرج من المخرج A!",

        // Mistakes (report)
        ["Picked up an extinguisher before raising the alarm"] = "أمسك الطفاية قبل إطلاق الإنذار",
        ["Picked water for an electrical fire"] = "اختار الماء لحريق كهربائي",
        ["Sprayed water on an electrical fire"] = "رشّ الماء على حريق كهربائي",
        ["The fire grew too big to fight"] = "كبر الحريق ولم تعد مكافحته ممكنة",
        ["Went toward Exit B through the smoke"] = "اتجه إلى المخرج B عبر الدخان",
        ["Took too long to evacuate"] = "تأخر في الإخلاء",

        // Fire types, fire spread, coworker (DrillScenario, Coworker)
        ["Fire! A damaged power bank thrown in the waste bin overheated and set the papers on fire. Point at the red FIRE ALARM button near Exit A and press Grip."] =
            "حريق! باور بانك تالف رُمي في سلة المهملات سخن وأشعل الأوراق. أشِر إلى زر إنذار الحريق الأحمر بجانب المخرج A واضغط الزر الجانبي.",
        ["Fire! A perfume bottle tipped over next to a lit incense burner on the manager's desk and caught fire. Point at the red FIRE ALARM button near Exit A and press Grip."] =
            "حريق! انقلبت قارورة عطر بجانب مبخرة مشتعلة على مكتب المدير واشتعلت. أشِر إلى زر إنذار الحريق الأحمر بجانب المخرج A واضغط الزر الجانبي.",
        ["The fire is small and Exit A is behind you. Grab the right extinguisher for a paper fire (Class A)."] =
            "الحريق صغير والمخرج A خلفك. امسك الطفاية المناسبة لحريق أوراق (الفئة A).",
        ["The fire is small and Exit A is behind you. Grab the right extinguisher for a burning liquid (Class B)."] =
            "الحريق صغير والمخرج A خلفك. امسك الطفاية المناسبة لسائل مشتعل (الفئة B).",
        ["Correct. Water is the best choice for burning paper, wood and cloth (Class A). It cools the fire so it does not start again."] =
            "صحيح. الماء هو الأفضل لحرائق الورق والخشب والقماش (الفئة A)، فهو يبرّد النار فلا تشتعل من جديد.",
        ["Dry powder works on paper fires too, but it makes a mess and does not cool like water. Water is better here."] =
            "البودرة تنفع مع حرائق الورق أيضًا، لكنها تترك فوضى ولا تبرّد مثل الماء. الماء أفضل هنا.",
        ["Not a good choice. CO2 does not cool burning paper, so the fire can start again. Water is the right choice here."] =
            "ليس اختيارًا جيدًا. طفاية CO2 لا تبرّد الورق المشتعل، فقد تشتعل النار من جديد. الماء هو الاختيار الصحيح هنا.",
        ["Correct. CO2 smothers a burning liquid (Class B) and leaves no residue."] =
            "صحيح. طفاية CO2 تخنق السائل المشتعل (الفئة B) ولا تترك أثرًا.",
        ["Correct. Dry powder quickly knocks down a burning liquid (Class B)."] =
            "صحيح. البودرة تُخمد السائل المشتعل (الفئة B) بسرعة.",
        ["Wrong! Water spreads a burning liquid and makes the fire bigger. Put it down and pick another one."] =
            "خطأ! الماء ينشر السائل المشتعل ويكبّر الحريق. ضعها واختر طفاية أخرى.",
        ["Water spreads the burning liquid and makes the fire bigger!"] = "الماء ينشر السائل المشتعل ويكبّر الحريق!",
        ["CO2 does not cool burning paper. Water or dry powder works better."] = "طفاية CO2 لا تبرّد الورق المشتعل. الماء أو البودرة أفضل.",
        ["This is a paper fire (Class A). Read the labels: which one cools burning paper?"] = "هذا حريق أوراق (الفئة A). اقرأ الملصقات: أيّها يبرّد الورق المشتعل؟",
        ["This is a burning liquid (Class B). Read the labels: which ones are safe for liquids?"] = "هذا سائل مشتعل (الفئة B). اقرأ الملصقات: أيّها آمنة مع السوائل؟",
        ["The fire is spreading! Act fast, or stop and evacuate."] = "الحريق ينتشر! تصرّف بسرعة، أو توقّف واخرج.",
        ["Good! Your coworker had headphones on and could not hear the alarm. He is leaving now."] =
            "أحسنت! زميلك كان يلبس سماعات ولم يسمع الإنذار. هو يخرج الآن.",
        ["You are out of the building. Now walk to the ASSEMBLY POINT (the green circle)."] =
            "أنت خارج المبنى الآن. امشِ إلى نقطة التجمع (الدائرة الخضراء).",
        ["Not everyone may have heard the alarm. If it is safe, help others get out too."] =
            "ربما لم يسمع الجميع الإنذار. إذا كان ذلك آمنًا، ساعد الآخرين على الخروج.",
        ["Your coworker is still at his desk with his headphones on. He did not hear the alarm."] =
            "زميلك ما زال على مكتبه ويلبس السماعات. لم يسمع الإنذار.",
        ["Picked CO2 for a paper fire"] = "اختار CO2 لحريق أوراق",
        ["Picked water for a burning liquid"] = "اختار الماء لسائل مشتعل",
        ["Sprayed water on a burning liquid"] = "رشّ الماء على سائل مشتعل",
        ["Waited too long: the fire spread"] = "تأخر كثيرًا فانتشر الحريق",
        ["Did not warn the coworker with headphones"] = "لم ينبّه الزميل الذي يلبس السماعات",

        // Quiz before and after (TrainingQuiz)
        ["You see a small fire in the office. What should you do first?"] = "ترى حريقًا صغيرًا في المكتب. ما أول شيء تفعله؟",
        ["Raise the alarm"] = "أطلق الإنذار",
        ["Grab the nearest extinguisher"] = "امسك أقرب طفاية",
        ["Open a window to let the smoke out"] = "افتح نافذة ليخرج الدخان",
        ["Where do you aim an extinguisher?"] = "إلى أين توجّه الطفاية؟",
        ["At the base of the fire"] = "إلى قاعدة النار",
        ["At the top of the flames"] = "إلى أعلى اللهب",
        ["At the smoke"] = "إلى الدخان",
        ["Which extinguisher must you never use on an electrical fire?"] = "أي طفاية يجب ألا تستخدمها أبدًا على حريق كهربائي؟",
        ["Water"] = "الماء",
        ["Dry powder"] = "البودرة",
        ["How sure are you that you could deal with a small office fire safely? 1 = not sure at all, 5 = very sure."] =
            "ما مدى ثقتك بأنك تستطيع التعامل مع حريق مكتبي صغير بأمان؟ 1 = غير واثق أبدًا، 5 = واثق جدًا.",
        ["When should you NOT fight a fire, and leave instead?"] = "متى يجب ألا تكافح الحريق وتخرج بدلًا من ذلك؟",
        ["When it is bigger than a waste bin"] = "عندما يكون أكبر من سلة المهملات",
        ["When it is small and you have the right extinguisher"] = "عندما يكون صغيرًا ومعك الطفاية المناسبة",
        ["When the alarm is already ringing"] = "عندما يكون الإنذار يرنّ بالفعل",
        ["There is smoke in the room. How should you leave?"] = "يوجد دخان في الغرفة. كيف تخرج؟",
        ["Stay low and use the nearest safe exit"] = "ابقَ منخفضًا واستخدم أقرب مخرج آمن",
        ["Take the elevator"] = "استخدم المصعد",
        ["Stand up and run through the smoke"] = "قف واركض عبر الدخان",
        ["You discover a small fire in the office. What is your first action?"] = "اكتشفت حريقًا صغيرًا في المكتب. ما أول تصرّف تقوم به؟",
        ["Raise the alarm at the nearest call point"] = "أطلق الإنذار من أقرب نقطة إنذار",
        ["Try to put it out before it spreads"] = "حاول إطفاءه قبل أن ينتشر",
        ["Phone your manager to report it"] = "اتصل بمديرك لإبلاغه",
        ["When using an extinguisher, where should you aim?"] = "عند استخدام الطفاية، إلى أين توجّهها؟",
        ["At the centre of the flames"] = "إلى وسط اللهب",
        ["A laptop charger is on fire. Which extinguisher is the best choice?"] = "شاحن لابتوب يحترق. ما أفضل طفاية لهذا الحريق؟",
        ["Papers in a waste bin are burning. Which extinguisher is the best choice?"] = "أوراق تحترق في سلة المهملات. ما أفضل طفاية لهذا الحريق؟",
        ["Spilled perfume is burning on a desk. Which extinguisher must you NOT use?"] = "عطر مسكوب يحترق على مكتب. أي طفاية يجب ألا تستخدمها؟",
        ["Smoke is filling the room. How should you leave?"] = "الدخان يملأ الغرفة. كيف تخرج؟",
        ["Wait in the room until help arrives"] = "انتظر في الغرفة حتى تصل المساعدة",
        ["Cover your nose and walk out standing up"] = "غطِّ أنفك واخرج وأنت واقف",
        ["Before the training: how sure are you?"] = "قبل التدريب: ما مدى ثقتك؟",
        ["After the training: how sure are you?"] = "بعد التدريب: ما مدى ثقتك؟",

        // Incense burner hazard, Exit B blocked by boxes
        ["A lit incense burner right next to perfume. Perfume is mostly alcohol and catches fire easily. Keep burners away from anything that can burn, and never leave them burning alone."] =
            "مبخرة مشتعلة بجانب العطر مباشرة. العطر أغلبه كحول ويشتعل بسهولة. أبعد المبخرة عن أي شيء قابل للاشتعال، ولا تتركها مشتعلة دون مراقبة.",
        ["Boxes are blocking this exit. Use Exit A and stay low."] = "الصناديق تسدّ هذا المخرج. استخدم المخرج A وابقَ منخفضًا.",
        ["Boxes are blocking Exit B: DO NOT USE it. Leave through Exit A and stay low under the smoke."] =
            "الصناديق تسدّ المخرج B: لا تستخدمه. اخرج من المخرج A وابقَ منخفضًا تحت الدخان.",
        ["Boxes are blocking Exit B. Turn around and leave through Exit A."] = "الصناديق تسدّ المخرج B. ارجع واخرج من المخرج A.",
        ["Went toward the blocked Exit B"] = "اتجه إلى المخرج B المسدود",
        ["Check under and on the desks, near the kettle, and in front of the exits."] = "افحص تحت المكاتب وفوقها، وقرب الغلاية، وأمام المخارج.",

        // Report
        ["<b>Training report</b>"] = "<b>تقرير التدريب</b>",
        ["<i>This is a training aid. It does not replace certified fire safety training.</i>"] =
            "<i>هذا تدريب مساعد ولا يغني عن تدريب السلامة المعتمد.</i>",

        // Fixed texts in the scene
        // FIRE ALARM, PRESS, WATER and POWDER labels stay in English: that is the standard printed on real equipment.
        ["Fire Safety Training"] = "تدريب السلامة من الحرائق",
        ["START TRAINING"] = "ابدأ التدريب",
        ["RESTART"] = "إعادة التدريب",
        ["Training Report"] = "تقرير التدريب",
        ["ASSEMBLY POINT"] = "نقطة التجمع",
        ["<b>DO NOT USE</b>"] = "<b>ممنوع الاستخدام</b>",
        ["Fire drill:"] = "تمرين حريق:",
        ["Safety Officer"] = "مسؤول السلامة",
        ["Salem"] = "سالم",
        ["Exit A → Assembly Point"] = "المخرج A ← نقطة التجمع",
    };

    // Messages with numbers in them.
    static readonly List<KeyValuePair<Regex, System.Func<Match, string>>> Rules = new List<KeyValuePair<Regex, System.Func<Match, string>>>
    {
        R(@"^Look around the office\. Point at each fire hazard and press Grip\. Found (\d+) of (\d+)\.$",
          m => $"انظر حولك في المكتب. أشِر إلى كل خطر حريق واضغط الزر الجانبي. وجدت {m.Groups[1]} من {m.Groups[2]}."),
        R(@"^Hint: (.*)$", m => "تلميح: " + TLine(m.Groups[1].Value)),
        R(@"^Well done! You found all (\d+) hazards\.$", m => $"أحسنت! وجدت كل المخاطر ({m.Groups[1]} من {m.Groups[1]})."),
        R(@"^Total time: (\d+) min (\d+) s$", m => $"الوقت الكلي: {m.Groups[1]} د {m.Groups[2]} ث"),
        R(@"^Mistakes: (\d+)$", m => $"الأخطاء: {m.Groups[1]}"),
        R(@"^- (.*)$", m => "- " + TLine(m.Groups[1].Value)),
        R(@"^Questions asked to the AI instructor: (\d+)$", m => $"أسئلة للمدرّب الذكي: {m.Groups[1]}"),
        R(@"^Score: (\d+)/100$", m => $"الدرجة: {m.Groups[1]}/100"),
        R(@"^Quiz: before (\d+)/(\d+), after (\d+)/(\d+)$", m => $"الاختبار: قبل {m.Groups[1]}/{m.Groups[2]}، بعد {m.Groups[3]}/{m.Groups[4]}"),
        R(@"^Confidence: before (\d+)/5, after (\d+)/5$", m => $"الثقة: قبل {m.Groups[1]}/5، بعد {m.Groups[2]}/5"),
        R(@"^Before the training: question (\d+) of (\d+)$", m => $"قبل التدريب: السؤال {m.Groups[1]} من {m.Groups[2]}"),
        R(@"^After the training: question (\d+) of (\d+)$", m => $"بعد التدريب: السؤال {m.Groups[1]} من {m.Groups[2]}"),
        R(@"^(\d)\. ([A-Za-z ]+): (.*)$", m => $"{m.Groups[1]}. {Label(m.Groups[2].Value)}: {Result(m.Groups[3].Value)}"),
        // The welcome text on the start panel (FireDrillExtras adds a size tag in the middle).
        R(@"^Find (\d) fire hazards, raise the alarm", m => $"اعثر على {m.Groups[1]} مخاطر حريق، وأطلق الإنذار، وأطفئ الحريق بالطفاية المناسبة، ثم اخرج بأمان."),
        R(@"^(</?size[^>]*>)?This is a training aid only\.(.*)$", m => m.Groups[1].Value + "هذا تدريب مساعد فقط ولا يغني عن تدريب السلامة المعتمد. اتبع دائمًا خطة الطوارئ في مبناك."),
    };

    static KeyValuePair<Regex, System.Func<Match, string>> R(string pattern, System.Func<Match, string> f)
        => new KeyValuePair<Regex, System.Func<Match, string>>(new Regex(pattern), f);

    static string Label(string l)
    {
        switch (l)
        {
            case "Inspection": return "الفحص";
            case "Alarm": return "الإنذار";
            case "Extinguisher choice": return "اختيار الطفاية";
            case "Fire": return "الحريق";
            case "Evacuation": return "الإخلاء";
            case "Coworker": return "الزميل";
            default: return l;
        }
    }

    static string Result(string r)
    {
        if (r == "not done") return "لم تُنفَّذ";
        Match m;
        string sec(Match x, int g) => $"، {x.Groups[g]} ث";
        if ((m = Regex.Match(r, @"^Found (\d+) of (\d+) hazards \((\d+) s\)$")).Success) return $"وجد {m.Groups[1]} من {m.Groups[2]} مخاطر" + sec(m, 3);
        if ((m = Regex.Match(r, @"^Alarm raised \((\d+) s\)$")).Success) return "أطلق الإنذار" + sec(m, 1);
        if ((m = Regex.Match(r, @"^Picked (\w+) \((\d+) s\)$")).Success) return "اختار " + Type(m.Groups[1].Value) + sec(m, 2);
        if ((m = Regex.Match(r, @"^Fire put out with (\w+) \((\d+) s\)$")).Success) return "أطفأ الحريق بـ" + Type(m.Groups[1].Value) + sec(m, 2);
        if ((m = Regex.Match(r, @"^Extinguishers empty, fire still burning, evacuated \((\d+) s\)$")).Success) return "فرغت الطفايات والحريق مشتعل فأخلى المكان" + sec(m, 1);
        if ((m = Regex.Match(r, @"^Fire too big, had to evacuate \((\d+) s\)$")).Success) return "كبر الحريق واضطر للإخلاء" + sec(m, 1);
        if ((m = Regex.Match(r, @"^Reached the assembly point \((\d+) s\)$")).Success) return "وصل إلى نقطة التجمع" + sec(m, 1);
        if ((m = Regex.Match(r, @"^Warned \((\d+) s after the fire started\)$")).Success) return $"نبّهه بعد {m.Groups[1]} ث من بدء الحريق";
        if (r == "Not warned") return "لم ينبّهه";
        return r;
    }

    // ---------- Fixed texts in the scene ----------
    static readonly Dictionary<TMP_Text, string> sceneEnglish = new Dictionary<TMP_Text, string>();
    static readonly string[] skipObjects = { "UI_AIPanel" };   // the AI panel stays in English

    public static void ApplyToScene()
    {
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || InSkipped(t.transform)) continue;
            if (!sceneEnglish.ContainsKey(t))
            {
                string en = t.text;
                if (string.IsNullOrEmpty(en) || T(en) == en) continue;   // nothing to translate (or a live message)
                if (IsLiveText(t)) continue;
                sceneEnglish[t] = en;
            }
            Show(t, sceneEnglish[t]);
        }
    }

    static bool InSkipped(Transform tr)
    {
        for (; tr != null; tr = tr.parent)
            foreach (var s in skipObjects) if (tr.name == s) return true;
        return false;
    }

    // The step, feedback and report texts are filled by TrainingUI; do not treat them as fixed texts.
    static bool IsLiveText(TMP_Text t)
    {
        var tm = TrainingManager.Instance;
        if (tm == null || tm.ui == null) return false;
        var ui = tm.ui;
        return t == ui.stepText || t == ui.instructionText || t == ui.feedbackText || t == ui.reportText;
    }

    public static void ClearSceneCache()
    {
        sceneEnglish.Clear();
        originalAlign.Clear();
        originalLineSpacing.Clear();
        originalSize.Clear();
    }
}

// Adds the language button to the start panel and re-applies the language after every scene load.
public class LangSetup : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        AddToScene();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<LangSetup>() == null)
            new GameObject("LangSetup").AddComponent<LangSetup>();
    }

    TMP_Text buttonLabel;
    TrainingStep lastStep;

    // Awake: before FireDrillExtras.Start, so the new button also gets the click sound.
    void Awake()
    {
        Lang.ClearSceneCache();
        try { MakeButton(); }
        catch (System.Exception e) { Debug.LogWarning("LangSetup: button skipped: " + e.Message); }
    }

    IEnumerator Start()
    {
        yield return null;   // after FireDrillExtras has adjusted the start panel
        yield return null;
        Lang.ApplyToScene();
        UpdateButtonLabel();
        FitStartPanel();
    }

    void MakeButton()
    {
        var start = GameObject.Find("UI_Start");
        if (start == null) return;
        var original = start.transform.Find("Btn_Start");
        if (original == null) return;

        var copy = Instantiate(original.gameObject, original.parent);
        copy.name = "Btn_Language";
        var rt = copy.GetComponent<RectTransform>();
        // Bottom row, to the right of START TRAINING (same height), clear of the title and the panel edges.
        rt.anchoredPosition = new Vector2(365f, -200f);
        rt.sizeDelta = new Vector2(180f, 64f);

        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();   // drop the copied "Start Training" call
        button.onClick.AddListener(Toggle);

        buttonLabel = copy.GetComponentInChildren<TMP_Text>(true);
        if (buttonLabel != null)
        {
            buttonLabel.enableAutoSizing = false;
            buttonLabel.fontSize = 26;
            UpdateButtonLabel();   // now, so the scene translation never mistakes it for "START TRAINING"
        }
    }

    void Toggle()
    {
        var tm = TrainingManager.Instance;
        if (tm != null && tm.CurrentStep != TrainingStep.Welcome) return;   // only before the training starts
        Lang.SetArabic(!Lang.Arabic);
        Lang.ApplyToScene();
        UpdateButtonLabel();
        FitStartPanel();
        VoiceGuide.Say(1, true);
    }

    // Arabic letters are taller: give the start panel title more room above the text (Arabic only).
    RectTransform title, body;
    Vector2 titlePos, bodyPos;
    float bodySize;
    bool bodyAuto;
    void FitStartPanel()
    {
        var start = GameObject.Find("UI_Start");
        if (start == null) return;
        if (title == null)
        {
            var t = start.transform.Find("TitleText");
            var b = start.transform.Find("BodyText");
            if (t == null || b == null) return;
            title = t as RectTransform; body = b as RectTransform;
            titlePos = title.anchoredPosition;
            bodyPos = body.anchoredPosition;
            bodySize = b.GetComponent<TMP_Text>().fontSize;
            bodyAuto = b.GetComponent<TMP_Text>().enableAutoSizing;
        }
        var bodyText = body.GetComponent<TMP_Text>();
        if (Lang.Arabic)
        {
            title.anchoredPosition = titlePos + new Vector2(0f, 22f);   // title up
            bodyText.enableAutoSizing = false;
            bodyText.fontSize = bodySize * 0.85f;                       // body a little smaller
            // The Arabic lines are taller, so the text grew out of the top of its box into the title.
            // Start it at the top of its box instead, so it can only grow downward.
            bodyText.verticalAlignment = VerticalAlignmentOptions.Top;
            body.anchoredPosition = bodyPos + new Vector2(0f, 12f);   // a little closer under the title
        }
        else
        {
            title.anchoredPosition = titlePos;
            body.anchoredPosition = bodyPos;
            bodyText.enableAutoSizing = bodyAuto;
            bodyText.fontSize = bodySize;
        }
    }

    void UpdateButtonLabel()
    {
        if (buttonLabel == null) return;
        // The button shows the OTHER language: the one you switch to.
        if (Lang.Arabic) { buttonLabel.isRightToLeftText = false; buttonLabel.text = "English"; }
        else Lang.ShowArabicText(buttonLabel, "العربية");
    }

    void Update()
    {
        var tm = TrainingManager.Instance;
        if (tm == null || tm.CurrentStep == lastStep) return;
        lastStep = tm.CurrentStep;
        Lang.ApplyToScene();   // signs that appear later (for example the DO NOT USE sign at Exit B)
    }
}
