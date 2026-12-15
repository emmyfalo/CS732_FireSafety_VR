using System.Collections.Generic;
using System.Text;

// TextMeshPro draws each Arabic letter in its "alone" form and does not join them.
// This turns the letters into their joined forms (start / middle / end of a word, and the lam-alef ligature),
// so they connect. The text is then shown with TMP's right-to-left mode (isRightToLeftText), which lays the
// characters out from right to left. Latin words and numbers inside Arabic (CO2, Exit A, 78) are reversed here
// first, so that right-to-left layout shows them the normal way round.
public static class ArabicShaper
{
    // isolated, final, initial, medial (0 = this letter never joins to the next one)
    static readonly Dictionary<char, int[]> Forms = new Dictionary<char, int[]>
    {
        ['\u0621'] = new[] { 0xFE80, 0, 0, 0 },
        ['\u0622'] = new[] { 0xFE81, 0xFE82, 0, 0 },
        ['\u0623'] = new[] { 0xFE83, 0xFE84, 0, 0 },
        ['\u0624'] = new[] { 0xFE85, 0xFE86, 0, 0 },
        ['\u0625'] = new[] { 0xFE87, 0xFE88, 0, 0 },
        ['\u0626'] = new[] { 0xFE89, 0xFE8A, 0xFE8B, 0xFE8C },
        ['\u0627'] = new[] { 0xFE8D, 0xFE8E, 0, 0 },
        ['\u0628'] = new[] { 0xFE8F, 0xFE90, 0xFE91, 0xFE92 },
        ['\u0629'] = new[] { 0xFE93, 0xFE94, 0, 0 },
        ['\u062A'] = new[] { 0xFE95, 0xFE96, 0xFE97, 0xFE98 },
        ['\u062B'] = new[] { 0xFE99, 0xFE9A, 0xFE9B, 0xFE9C },
        ['\u062C'] = new[] { 0xFE9D, 0xFE9E, 0xFE9F, 0xFEA0 },
        ['\u062D'] = new[] { 0xFEA1, 0xFEA2, 0xFEA3, 0xFEA4 },
        ['\u062E'] = new[] { 0xFEA5, 0xFEA6, 0xFEA7, 0xFEA8 },
        ['\u062F'] = new[] { 0xFEA9, 0xFEAA, 0, 0 },
        ['\u0630'] = new[] { 0xFEAB, 0xFEAC, 0, 0 },
        ['\u0631'] = new[] { 0xFEAD, 0xFEAE, 0, 0 },
        ['\u0632'] = new[] { 0xFEAF, 0xFEB0, 0, 0 },
        ['\u0633'] = new[] { 0xFEB1, 0xFEB2, 0xFEB3, 0xFEB4 },
        ['\u0634'] = new[] { 0xFEB5, 0xFEB6, 0xFEB7, 0xFEB8 },
        ['\u0635'] = new[] { 0xFEB9, 0xFEBA, 0xFEBB, 0xFEBC },
        ['\u0636'] = new[] { 0xFEBD, 0xFEBE, 0xFEBF, 0xFEC0 },
        ['\u0637'] = new[] { 0xFEC1, 0xFEC2, 0xFEC3, 0xFEC4 },
        ['\u0638'] = new[] { 0xFEC5, 0xFEC6, 0xFEC7, 0xFEC8 },
        ['\u0639'] = new[] { 0xFEC9, 0xFECA, 0xFECB, 0xFECC },
        ['\u063A'] = new[] { 0xFECD, 0xFECE, 0xFECF, 0xFED0 },
        ['\u0641'] = new[] { 0xFED1, 0xFED2, 0xFED3, 0xFED4 },
        ['\u0642'] = new[] { 0xFED5, 0xFED6, 0xFED7, 0xFED8 },
        ['\u0643'] = new[] { 0xFED9, 0xFEDA, 0xFEDB, 0xFEDC },
        ['\u0644'] = new[] { 0xFEDD, 0xFEDE, 0xFEDF, 0xFEE0 },
        ['\u0645'] = new[] { 0xFEE1, 0xFEE2, 0xFEE3, 0xFEE4 },
        ['\u0646'] = new[] { 0xFEE5, 0xFEE6, 0xFEE7, 0xFEE8 },
        ['\u0647'] = new[] { 0xFEE9, 0xFEEA, 0xFEEB, 0xFEEC },
        ['\u0648'] = new[] { 0xFEED, 0xFEEE, 0, 0 },
        ['\u0649'] = new[] { 0xFEEF, 0xFEF0, 0, 0 },
        ['\u064A'] = new[] { 0xFEF1, 0xFEF2, 0xFEF3, 0xFEF4 },
    };

    // lam + alef: isolated, final
    static readonly Dictionary<char, int[]> LamAlef = new Dictionary<char, int[]>
    {
        ['\u0622'] = new[] { 0xFEF5, 0xFEF6 },
        ['\u0623'] = new[] { 0xFEF7, 0xFEF8 },
        ['\u0625'] = new[] { 0xFEF9, 0xFEFA },
        ['\u0627'] = new[] { 0xFEFB, 0xFEFC },
    };

    const char Tatweel = '\u0640';
    const char Lam = '\u0644';

    static bool IsMark(char c) => (c >= '\u064B' && c <= '\u065F') || c == '\u0670' || (c >= '\u0610' && c <= '\u061A');
    static bool JoinsNext(char c) => c == Tatweel || (Forms.TryGetValue(c, out var f) && f[2] != 0);
    static bool JoinsPrev(char c) => c == Tatweel || (Forms.ContainsKey(c) && c != '\u0621');
    static bool IsArabic(char c) => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFB50' && c <= '\uFEFF');
    static bool IsStrongLtr(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '\u2082';

    public static string Shape(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            // Rich-text tags like <b> or <size=70%> are kept as they are.
            if (text[i] == '<')
            {
                int end = text.IndexOf('>', i);
                if (end > i) { sb.Append(text, i, end - i + 1); i = end + 1; continue; }
            }
            int next = text.IndexOf('<', i);
            if (next < 0) next = text.Length;
            sb.Append(ShapePart(text.Substring(i, next - i)));
            i = next;
        }
        return sb.ToString();
    }

    static string ShapePart(string s)
    {
        // 1. Drop the small vowel marks (TMP cannot place them on the letters).
        var plain = new StringBuilder(s.Length);
        foreach (char c in s) if (!IsMark(c)) plain.Append(c);
        string p = plain.ToString();

        // 2. Joined letter forms.
        var outp = new StringBuilder(p.Length);
        for (int i = 0; i < p.Length; i++)
        {
            char c = p[i];
            char prev = i > 0 ? p[i - 1] : '\0';
            char next = i + 1 < p.Length ? p[i + 1] : '\0';
            bool joinPrev = prev != '\0' && JoinsNext(prev) && JoinsPrev(c);

            if (c == Lam && LamAlef.TryGetValue(next, out var la))
            {
                outp.Append((char)(joinPrev ? la[1] : la[0]));
                i++;   // the alef is part of the ligature
                continue;
            }
            if (!Forms.TryGetValue(c, out var f)) { outp.Append(c); continue; }

            bool joinNext = next != '\0' && JoinsPrev(next) && JoinsNext(c);
            int form;
            if (joinPrev && joinNext) form = f[3];
            else if (joinPrev) form = f[1];
            else if (joinNext) form = f[2];
            else form = f[0];
            if (form == 0) form = f[0];
            outp.Append((char)form);
        }

        // 3. Latin words and numbers: reverse each run, so right-to-left layout shows it the right way round.
        //    Brackets outside those runs are mirrored.
        char[] a = outp.ToString().ToCharArray();
        int k = 0;
        while (k < a.Length)
        {
            if (!IsStrongLtr(a[k]))
            {
                a[k] = Mirror(a[k]);
                k++;
                continue;
            }
            int start = k, last = k;
            int j = k + 1;
            while (j < a.Length && a[j] != '\n' && !IsArabic(a[j]))
            {
                if (IsStrongLtr(a[j])) last = j;
                j++;
            }
            System.Array.Reverse(a, start, last - start + 1);
            k = last + 1;
        }
        return new string(a);
    }

    static char Mirror(char c)
    {
        switch (c)
        {
            case '(': return ')';
            case ')': return '(';
            case '[': return ']';
            case ']': return '[';
            case '{': return '}';
            case '}': return '{';
            default: return c;
        }
    }
}
