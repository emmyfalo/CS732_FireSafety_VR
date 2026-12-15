#!/usr/bin/env python3
"""Makes Salem's spoken messages with the Mac's built-in voices.

Reads every message from the app (Assets/Scripts/Logic/Lang.cs: English -> Arabic table) and the AI instructor's
fixed answers and hints (Assets/Resources/TrainingContent.json, Assets/Scripts/AI/AIInstructor.cs), and saves
    Assets/Resources/Voice/Lines/en_<id>.aiff   (English, Daniel)
    Assets/Resources/Voice/Lines/ar_<id>.aiff   (Arabic, Majed)
<id> is the FNV-1a hash of the English text: the same as VoiceGuide.LineId() in RealismPlus.cs.
Files that already exist are skipped, so running it again only makes new or changed messages.
"""
import json
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "Assets", "Resources", "Voice", "Lines")
EN_VOICE, AR_VOICE = "Daniel", "Majed"


def line_id(s):
    h = 2166136261
    for unit in s.encode("utf-16-le").decode("utf-16-le"):
        h ^= ord(unit)
        h = (h * 16777619) & 0xFFFFFFFF
    return "%08x" % h


def clean(s):
    s = re.sub(r"<[^>]*>", "", s)
    return s.strip()


def spoken_en(s):   # help the English voice with a few words
    return s.replace("CO2", "C O 2").replace("Exit A", "Exit A,").replace("Exit B", "Exit B,")


def spoken_ar(s):
    # The Arabic voice skips Latin letters: say them the Arabic way.
    s = s.replace("CO2", "ثاني أكسيد الكربون").replace("EXIT", "الخروج").replace("PASS", "باس")
    s = re.sub(r"(?<![A-Za-z])A(?![A-Za-z0-9])", "إيه", s)
    s = re.sub(r"(?<![A-Za-z])B(?![A-Za-z0-9])", "بي", s)
    return s


AR_RATE, EN_RATE = "185", "170"   # Arabic a little faster, so sentences finish before the next message
VERSION = "2"                      # change this to remake every Arabic line (pronunciation or speed changed)


def lang_table():
    src = open(os.path.join(ROOT, "Assets", "Scripts", "Logic", "Lang.cs"), encoding="utf-8").read()
    start = src.index("static readonly Dictionary<string, string> AR")
    end = src.index("};", start)
    pairs = re.findall(r'\["((?:[^"\\]|\\.)*)"\]\s*=\s*"((?:[^"\\]|\\.)*)"', src[start:end], re.S)
    return {k: v for k, v in pairs}


def main():
    os.makedirs(OUT, exist_ok=True)
    voices = subprocess.run(["say", "-v", "?"], capture_output=True, text=True).stdout
    en_voice = EN_VOICE if re.search(r"^%s\s" % EN_VOICE, voices, re.M) else "Samantha"
    ar_voice = AR_VOICE if re.search(r"^%s\s" % AR_VOICE, voices, re.M) else None

    jobs = []   # (english key, language, text to say)
    for en, ar in lang_table().items():
        key = clean(en)
        # spoken messages are full sentences (not labels like "WATER" or report lines)
        if len(key) < 20 or not re.search(r"[.!?]", key) or en.startswith("<"):
            continue
        jobs.append((key, "en", spoken_en(key)))
        jobs.append((key, "ar", spoken_ar(clean(ar))))

    content = json.load(open(os.path.join(ROOT, "Assets", "Resources", "TrainingContent.json"), encoding="utf-8"))
    for item in content.get("faq", []):
        jobs.append((clean(item["answer"]), "en", spoken_en(clean(item["answer"]))))
    ai = open(os.path.join(ROOT, "Assets", "Scripts", "AI", "AIInstructor.cs"), encoding="utf-8").read()
    for m in re.findall(r'const string (?:NotInManual|OffTopic) = "((?:[^"\\]|\\.)*)"', ai):
        jobs.append((m, "en", m))

    # A new VERSION (pronunciation or speed changed): remove the old Arabic lines so they are made again.
    vfile = os.path.join(OUT, ".voice_version")
    old = open(vfile).read().strip() if os.path.exists(vfile) else ""
    if old != VERSION:
        for f in os.listdir(OUT):
            if f.startswith("ar_"):
                os.remove(os.path.join(OUT, f))
        open(vfile, "w").write(VERSION)
        print("Remaking all Arabic lines (new pronunciation/speed).")

    made = 0
    seen = set()
    for key, lang, text in jobs:
        name = "%s_%s.aiff" % (lang, line_id(key))
        if name in seen:
            continue
        seen.add(name)
        path = os.path.join(OUT, name)
        if os.path.exists(path):
            continue
        voice = en_voice if lang == "en" else ar_voice
        if voice is None:
            continue
        subprocess.run(["say", "-v", voice, "-r", AR_RATE if lang == "ar" else EN_RATE, "-o", path, text], check=True)
        made += 1
        print("made", name, "-", key[:60])
    print("Done: %d new voice lines (%d total)." % (made, len(seen)))


if __name__ == "__main__":
    sys.exit(main())
