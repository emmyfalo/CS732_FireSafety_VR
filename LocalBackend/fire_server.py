"""
CS 732 Final Project - VR Fire Safety Training: local AI server for the AI instructor.

The Quest app sends:  POST http://<this Mac's IP>:8000/ask   {"question": "...", "context": "..."}
This server returns:  {"answer": "..."}

"context" already contains our rules + the safety manual + the trainee's progress (built by AIInstructor.cs).
The question goes to a free AI model running on this Mac with Ollama (llama3.2). No API key anywhere.

Run:  python3 fire_server.py
Stop: Ctrl + C
The Quest and this Mac must be on the same Wi-Fi.
"""

import difflib
import json
import os
import subprocess
import tempfile
import re
import socket
import time
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import threading

HOST = "0.0.0.0"            # listen on the Wi-Fi too, so the Quest can reach this Mac
PORT = 8000
OLLAMA_URL = "http://localhost:11434/api/chat"
MODEL = "llama3.2"
SPEAK_VOICE = "Daniel"      # Salem's English voice (same as Tools/Make_Voice.command)

MAX_QUESTION = 300          # characters
MAX_CONTEXT = 8000          # characters (rules + manual + progress)
MIN_SECONDS_BETWEEN = 1.0   # simple rate limit

# Used only if the app sends no context.
FALLBACK_RULES = (
    "You are the fire safety instructor in a VR office fire drill. "
    "Answer ONLY fire safety questions. If the question is not about fire safety, reply exactly: "
    "I can only answer fire safety questions. Never suggest anything dangerous. "
    "Answer in at most 3 short, simple sentences."
)

# Small models sometimes refuse real fire questions, so make the scope explicit.
SCOPE_NOTE = (
    "\n\nIMPORTANT: Any question about fire, flames, smoke, water or other agents on a fire, "
    "extinguishers, alarms, exits, evacuation, the assembly point, or office hazards IS a fire safety "
    "question. Questions about the trainee's own progress in this training (current step, what to do next, "
    "hazards found or left, the alarm, the extinguisher picked, mistakes) are also allowed: answer them from the "
    "TRAINEE PROGRESS. Answer it like a friendly, real fire safety instructor: use the SAFETY MANUAL first, and "
    "you may add well-known, safe general fire safety advice when the manual does not cover it, but never "
    "contradict the manual. Explain WHY in simple words. Answer in 2 or 3 SHORT sentences, under 45 words in total. "
    "Questions about the alarm (including how to turn it off: explain that you must never turn it off during a fire), "
    "the room, where things are, the exits, the extinguishers, or the fire in this drill are allowed: use THIS TRAINING ROOM in the manual. "
    "The manual only describes THIS TRAINING ROOM. If asked about the rest of the building (for example how many "
    "extinguishers, exits, floors or people the whole building has), reply exactly: I don't know. Please ask your safety officer. "
    "Whenever you name an extinguisher for an electrical fire, also say that water must never be used on it. "
    "Only refuse questions that are clearly not about safety (for example geography, sport, maths, or "
    "entertainment) with: I can only answer fire safety questions."
)

# Words that show a question is about this drill. Used to fix typos ("aram" -> "alarm")
# and to retry when the small model wrongly refuses a real safety question.
SAFETY_WORDS = [
    "fire", "alarm", "smoke", "extinguisher", "extinguish", "exit", "evacuate", "evacuation", "assembly",
    "kettle", "paper", "papers", "power", "strip", "plug", "socket", "cable", "electrical", "electric",
    "water", "powder", "co2", "flame", "flames", "burn", "burning", "elevator", "stairs", "door", "safe",
    "safety", "hazard", "hazards", "emergency", "warden", "civil", "defense", "step", "training", "room",
    "911", "998", "112", "999", "call", "help", "police", "ambulance", "rescue",
]

# Questions the small model keeps refusing: answer them directly (checked in this order).
FIXED_ANSWERS = [
    (lambda q: "alarm" in q and any(w in q for w in ("off", "stop", "silence", "quiet", "reset", "disable", "mute")),
     "Never turn off the fire alarm during a fire, even if the fire looks out. It warns everyone to leave. "
     "Only the fire service or building management resets it after they check the building is safe."),
    (lambda q: any(w in q for w in (" walk", " move", "teleport", "turn around", "go around", "get around", "thumbstick", "joystick"))
               and not any(w in q for w in (" out", "exit", "leave", "evacuat", "assembly")),
     "To move: push the LEFT thumbstick to walk. To teleport: push the RIGHT thumbstick forward, aim the arc at the floor, and let go. Flick the right thumbstick left or right to turn. You can also take real steps in your play area."),
    (lambda q: any(w in q for w in ("grab", "pick up", "hold the", "which button", "what button", "controller", "trigger", "grip", "point at")),
     "Point at things with the controller ray. Press GRIP to grab an extinguisher, mark a hazard, or press the alarm. While holding an extinguisher, press the TRIGGER once to pull the pin, then hold it to spray."),
    (lambda q: any(w in q for w in ("911", "999", "112", "998", "emergency number", "call", "phone", "ambulance", "police")),
     "In Saudi Arabia, call Civil Defense on 998 (911 is the unified emergency number in many regions). "
     "Raise the alarm first, then call from a safe place and give your exact location."),
]
FALLBACK_SAFETY = ("In a fire: raise the alarm, call Civil Defense on 998, and leave through the nearest safe exit, "
                   "staying low under smoke. You can ask me about alarms, extinguishers, exits, or smoke.")
REFUSAL = "I can only answer fire safety questions."
COMMON_TYPOS = {"aram": "alarm", "alram": "alarm", "alrm": "alarm", "alaram": "alarm", "fier": "fire",
                "frie": "fire", "smok": "smoke", "exite": "exit", "extinguser": "extinguisher"}


def fix_typos(question):
    words = re.findall(r"[A-Za-z0-9]+|[^A-Za-z0-9]+", question)
    out = []
    for w in words:
        if w.lower() in COMMON_TYPOS:
            out.append(COMMON_TYPOS[w.lower()])
        elif w.isalpha() and len(w) >= 4 and w.lower() not in SAFETY_WORDS:
            m = difflib.get_close_matches(w.lower(), SAFETY_WORDS, n=1, cutoff=0.8)
            out.append(m[0] if m else w)
        else:
            out.append(w)
    return "".join(out)


def shorten(answer, max_words=55):
    """Keep answers small enough for the VR panel: whole sentences, about 55 words at most."""
    words = answer.split()
    if len(words) <= max_words:
        return answer
    cut = " ".join(words[:max_words])
    end = max(cut.rfind(". "), cut.rfind("! "), cut.rfind("? "))
    if end > 40:
        return cut[:end + 1]
    return cut.rstrip(",;: ") + "..."


def looks_like_safety(question):
    q = question.lower()
    return any(re.search(r"\b" + re.escape(w), q) for w in SAFETY_WORDS)


LOG_FILE = "server_log.txt"


def log(line):
    print(line)
    try:
        with open(LOG_FILE, "a", encoding="utf-8") as f:
            f.write(time.strftime("%H:%M:%S ") + line + "\n")
    except OSError:
        pass


_last_request = 0.0


# What the trainee should do next in each step (matches TrainingStep in TrainingManager.cs).
STEP_GUIDE = {
    "Welcome": "press Start Training on the start panel.",
    "Inspection": "look around the office and find the fire hazards: point at each one and press Grip.",
    "RaiseAlarm": "press the red FIRE ALARM button near Exit A first, before fighting the fire.",
    "ChooseExtinguisher": "pick the right extinguisher for this fire from the wall.",
    "Extinguish": "use PASS: pull the pin, aim low at the BASE of the fire, squeeze, and sweep side to side. "
                  "Only evacuate if the extinguisher is empty or the fire grows too big.",
    "Evacuate": "warn anyone who has not heard the alarm, stay low under the smoke, and leave through Exit A "
                "to the assembly point.",
    "Report": "read your report at the assembly point.",
}


def step_note(context):
    m = re.search(r"Current step:\s*(\w+)", context or "")
    if not m or m.group(1) not in STEP_GUIDE:
        return ""
    return (f"\n\nTHE TRAINEE IS NOW IN STEP '{m.group(1)}'. If they ask what to do now or next, tell them to "
            + STEP_GUIDE[m.group(1)] + " Do not tell them to do a later step yet.")


def ask_model(question, context):
    payload = {
        "model": MODEL,
        "stream": False,
        "keep_alive": "60m",    # keep the model loaded, so answers stay fast
        "options": {"temperature": 0.1, "num_predict": 140},
        "messages": [
            {"role": "system", "content": (context or FALLBACK_RULES) + SCOPE_NOTE + step_note(context)},
            {"role": "user", "content": question},
        ],
    }
    req = urllib.request.Request(
        OLLAMA_URL,
        data=json.dumps(payload).encode("utf-8"),
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=60) as resp:
        data = json.loads(resp.read().decode("utf-8"))
    return data.get("message", {}).get("content", "").strip()



# ---------- Training records (trainer view) ----------
# Each finished run is sent by the headset (POST /record) and kept in records.csv next to this file.
# The trainer opens http://<this laptop>:8000/trainer in a browser to see all runs, type in names,
# and download the CSV (http://<this laptop>:8000/records.csv).
import csv
import html
import io

RECORDS_LOCK = threading.Lock()   # the server answers several connections at once
RECORDS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "records.csv")
RECORD_FIELDS = ["run_id", "date_time", "trainee", "language", "fire_type", "total_time_s", "score", "mistakes_count",
                 "mistakes", "coworker_warned", "quiz_before", "quiz_after", "confidence_before", "confidence_after",
                 "ai_questions", "avg_fps", "pct_frames_below_72", "device"]


NEXT_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "next_trainee.txt")


def get_next_trainee():
    try:
        with open(NEXT_FILE, encoding="utf-8") as f:
            return f.read().strip()
    except OSError:
        return ""


def set_next_trainee(name):
    with open(NEXT_FILE, "w", encoding="utf-8") as f:
        f.write(name.strip()[:80])


def read_records():
    if not os.path.exists(RECORDS):
        return []
    with open(RECORDS, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def write_records(rows):
    with open(RECORDS, "w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=RECORD_FIELDS, extrasaction="ignore")
        w.writeheader()
        w.writerows(rows)


def _num(v):
    try:
        return float(str(v).split("/")[0])
    except (ValueError, TypeError):
        return None


def _avg(values):
    values = [v for v in values if v is not None]
    return sum(values) / len(values) if values else None


def trainer_page():
    rows = read_records()
    esc = html.escape
    def fmt(v, d=1):
        return "-" if v is None else f"{v:.{d}f}"
    n = len(rows)
    avg_score = _avg([_num(r.get("score")) for r in rows])
    q_before = _avg([_num(r.get("quiz_before")) for r in rows])
    q_after = _avg([_num(r.get("quiz_after")) for r in rows])
    c_before = _avg([_num(r.get("confidence_before")) for r in rows])
    c_after = _avg([_num(r.get("confidence_after")) for r in rows])
    fps = _avg([_num(r.get("avg_fps")) for r in rows])
    warned = [r for r in rows if r.get("coworker_warned") in ("yes", "no")]
    warned_pct = (100.0 * sum(r["coworker_warned"] == "yes" for r in warned) / len(warned)) if warned else None
    cards = [("Runs", str(n)), ("Average score", fmt(avg_score, 0) + " / 100"),
             ("Quiz before → after", f"{fmt(q_before)} → {fmt(q_after)} / 6"),
             ("Confidence before → after", f"{fmt(c_before)} → {fmt(c_after)} / 5"),
             ("Warned the coworker", "-" if warned_pct is None else f"{warned_pct:.0f} %"),
             ("Average FPS", fmt(fps))]
    cols = [("date_time", "Date"), ("trainee", "Trainee"), ("fire_type", "Fire"), ("total_time_s", "Time (s)"),
            ("score", "Score"), ("mistakes", "Mistakes"), ("coworker_warned", "Coworker"),
            ("quiz_before", "Quiz before"), ("quiz_after", "Quiz after"), ("confidence_before", "Conf. before"),
            ("confidence_after", "Conf. after"), ("language", "Language"), ("avg_fps", "FPS"),
            ("pct_frames_below_72", "% frames < 72")]
    head = "".join(f"<th>{esc(t)}</th>" for _, t in cols)
    body = []
    for r in reversed(rows):
        cells = []
        for key, _ in cols:
            v = esc(r.get(key, "") or "")
            if key == "trainee":
                rid = esc(r.get("run_id", ""))
                v = (f'<input value="{v}" data-id="{rid}" onchange="rename(this)" title="Type the name and press Enter">')
            elif key == "mistakes":
                v = v.replace("; ", "<br>") or "none"
            cells.append(f"<td>{v}</td>")
        body.append("<tr>" + "".join(cells) + "</tr>")
    rows_html = "".join(body) or f'<tr><td colspan="{len(cols)}" class="empty">No runs yet. Finish a drill in the headset and refresh.</td></tr>'
    nxt = get_next_trainee()
    next_html = (f'<div class="next"><b>Next trainee:</b> '
                 f'<input id="nx" value="{esc(nxt)}" placeholder="Name or employee ID" data-saved="{esc(nxt)}" onchange="setNext()" onkeydown="if(event.key===\'Enter\')setNext()">'
                 f'<button onclick="setNext()">Save</button> '
                 f'<span class="hint">{"The next finished run will be saved under this name." if nxt else "Type the name before you hand over the headset."}</span></div>')
    cards_html = "".join(f'<div class="card"><div class="k">{esc(k)}</div><div class="v">{esc(v)}</div></div>' for k, v in cards)
    return f"""<!DOCTYPE html><html><head><meta charset="utf-8"><title>Fire Safety Training: trainer view</title>

<style>
body{{font-family:-apple-system,Segoe UI,Arial,sans-serif;margin:24px;background:#f6f5f2;color:#1d1d1f}}
h1{{margin:0 0 4px;font-size:24px}} .sub{{color:#666;margin-bottom:18px}}
.cards{{display:flex;flex-wrap:wrap;gap:12px;margin-bottom:20px}}
.card{{background:#fff;border-radius:10px;padding:12px 16px;min-width:150px;box-shadow:0 1px 3px rgba(0,0,0,.08)}}
.k{{font-size:12px;color:#666}} .v{{font-size:22px;font-weight:600;margin-top:4px}}
table{{border-collapse:collapse;width:100%;background:#fff;border-radius:10px;overflow:hidden;box-shadow:0 1px 3px rgba(0,0,0,.08);font-size:13px}}
th,td{{padding:8px 10px;border-bottom:1px solid #eee;text-align:left;vertical-align:top}} th{{background:#c2410c;color:#fff;font-weight:600}}
td input{{border:1px solid #ddd;border-radius:6px;padding:4px 6px;width:130px}} .empty{{text-align:center;color:#888;padding:24px}}
.next{{background:#fff;border-radius:10px;padding:12px 16px;margin-bottom:16px;box-shadow:0 1px 3px rgba(0,0,0,.08)}}
.next input{{border:1px solid #ccc;border-radius:6px;padding:6px 8px;width:220px;margin:0 6px}}
.next button{{background:#c2410c;color:#fff;border:0;border-radius:6px;padding:7px 14px;cursor:pointer}} .hint{{color:#666;font-size:13px}}
a.btn{{display:inline-block;background:#c2410c;color:#fff;padding:8px 14px;border-radius:8px;text-decoration:none;margin-bottom:16px}}
</style></head><body>
<h1>Fire Safety Training: trainer view</h1>
<div class="sub">Every finished drill is listed here (newest first). Type a trainee's name and press Enter to save it. The page refreshes every 30 s.</div>
{next_html}
<a class="btn" href="/records.csv">Download CSV</a>
<div class="cards">{cards_html}</div>
<table><thead><tr>{head}</tr></thead><tbody>{rows_html}</tbody></table>
<script>
function setNext(){{fetch('/next',{{method:'POST',headers:{{'Content-Type':'application/json'}},
 body:JSON.stringify({{name:document.getElementById('nx').value}})}}).then(()=>location.reload())}}
function rename(el){{fetch('/rename',{{method:'POST',headers:{{'Content-Type':'application/json'}},
 body:JSON.stringify({{run_id:el.dataset.id,name:el.value}})}}).then(r=>{{el.style.borderColor=r.ok?'#16a34a':'#dc2626'}})}}
setInterval(()=>{{const n=document.getElementById('nx');if(document.activeElement.tagName!=='INPUT'&&(!n||n.value===n.dataset.saved))location.reload()}},30000);
</script></body></html>"""


class FireHandler(BaseHTTPRequestHandler):
    def send_json(self, status, answer):
        body = json.dumps({"answer": answer}).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    # Salem's voice for typed answers: macOS text-to-speech (the same voice as the app), returned as WAV.
    def do_speak(self):
        try:
            length = int(self.headers.get("Content-Length", 0))
            if length > 4000:
                return self.send_json(413, "The request is too large.")
            text = str(json.loads(self.rfile.read(length).decode("utf-8")).get("text", "")).strip()[:600]
        except (ValueError, json.JSONDecodeError):
            return self.send_json(400, "The request format was not recognized.")
        if not text:
            return self.send_json(400, "Nothing to say.")
        try:
            with tempfile.TemporaryDirectory() as d:
                txt, aiff, wav = (os.path.join(d, n) for n in ("t.txt", "a.aiff", "a.wav"))
                with open(txt, "w", encoding="utf-8") as f:
                    f.write(text)
                subprocess.run(["say", "-v", SPEAK_VOICE, "-r", "170", "-f", txt, "-o", aiff], check=True, timeout=30)
                subprocess.run(["afconvert", "-f", "WAVE", "-d", "LEI16@22050", aiff, wav], check=True, timeout=30)
                with open(wav, "rb") as f:
                    audio = f.read()
        except (OSError, subprocess.SubprocessError) as e:
            log(f"Speak failed: {e}")
            return self.send_json(500, "Could not make the voice.")
        log(f"Spoke:    {len(text)} characters for Salem")
        self.send_response(200)
        self.send_header("Content-Type", "audio/wav")
        self.send_header("Content-Length", str(len(audio)))
        self.end_headers()
        self.wfile.write(audio)


    def read_json(self, limit=20000):
        length = int(self.headers.get("Content-Length", 0))
        if length > limit:
            raise ValueError("too large")
        return json.loads(self.rfile.read(length).decode("utf-8"))

    def send_body(self, status, body, content_type, extra=None):
        data = body.encode("utf-8") if isinstance(body, str) else body
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(data)))
        for k, v in (extra or {}).items():
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        path = self.path.split("?")[0]
        if path in ("/", "/trainer"):
            return self.send_body(200, trainer_page(), "text/html; charset=utf-8")
        if path == "/records.csv":
            rows = read_records()
            buf = io.StringIO()
            w = csv.DictWriter(buf, fieldnames=RECORD_FIELDS, extrasaction="ignore")
            w.writeheader()
            w.writerows(rows)
            # UTF-8 with BOM so Excel shows Arabic names correctly
            return self.send_body(200, "﻿" + buf.getvalue(), "text/csv; charset=utf-8",
                                  {"Content-Disposition": 'attachment; filename="fire_drill_records.csv"'})
        return self.send_json(404, "Unknown address.")

    def do_record(self):
        try:
            data = self.read_json()
        except (ValueError, json.JSONDecodeError):
            return self.send_json(400, "The request format was not recognized.")
        row = {k: str(data.get(k, ""))[:500] for k in RECORD_FIELDS}
        if not row["run_id"]:
            return self.send_json(400, "No run id.")
        nxt = get_next_trainee()
        if nxt and row["trainee"].startswith("Trainee "):
            row["trainee"] = nxt          # the name the trainer typed before the run
            set_next_trainee("")          # one name per run
        rows = read_records()
        rows = [r for r in rows if r.get("run_id") != row["run_id"]] + [row]
        write_records(rows)
        log(f"Training record saved: {row['trainee']}, score {row['score']}, quiz {row['quiz_before']} -> {row['quiz_after']}")
        return self.send_json(200, "saved")

    def do_rename(self):
        try:
            data = self.read_json(4000)
        except (ValueError, json.JSONDecodeError):
            return self.send_json(400, "The request format was not recognized.")
        rid = str(data.get("run_id", ""))
        name = str(data.get("name", "")).strip()[:80]
        rows = read_records()
        hit = False
        for r in rows:
            if r.get("run_id") == rid:
                r["trainee"] = name or r.get("trainee", "")
                hit = True
        if not hit:
            return self.send_json(404, "Run not found.")
        write_records(rows)
        return self.send_json(200, "renamed")

    def do_POST(self):
        global _last_request
        if self.path == "/record":
            with RECORDS_LOCK:
                return self.do_record()   # training records (trainer view)
        if self.path == "/rename":
            with RECORDS_LOCK:
                return self.do_rename()
        if self.path == "/next":
            try:
                set_next_trainee(str(self.read_json(2000).get("name", "")))
            except (ValueError, json.JSONDecodeError, OSError):
                return self.send_json(400, "The request format was not recognized.")
            return self.send_json(200, "saved")
        if self.path == "/speak":
            return self.do_speak()   # not rate-limited: it always follows an answer
        if self.path not in ("/ask", "/guide"):
            return self.send_json(404, "Unknown address.")

        now = time.time()
        if now - _last_request < MIN_SECONDS_BETWEEN:
            return self.send_json(429, "Please wait a moment before asking again.")
        _last_request = now

        try:
            length = int(self.headers.get("Content-Length", 0))
            if length > 40000:
                return self.send_json(413, "The request is too large.")
            data = json.loads(self.rfile.read(length).decode("utf-8"))
            question = str(data.get("question", "")).strip()
            context = str(data.get("context", "")).strip()
        except (ValueError, json.JSONDecodeError):
            return self.send_json(400, "The request format was not recognized.")

        if not question:
            return self.send_json(400, "Please enter a question.")
        if len(question) > MAX_QUESTION or len(context) > MAX_CONTEXT:
            return self.send_json(413, "The question is too long.")

        log("Question: " + question)
        started = time.time()
        fixed = fix_typos(question)
        if fixed != question:
            log("Fixed typos: " + fixed)
        q_low = " " + fixed.lower() + " "
        direct = next((a for test, a in FIXED_ANSWERS if test(q_low)), None)
        if direct:
            log(f"Answer:   {direct}   (fixed answer)")
            return self.send_json(200, direct)
        try:
            answer = ask_model(fixed, context)
            if REFUSAL.lower().rstrip(".") in answer.lower() and looks_like_safety(fixed):
                # Small models sometimes refuse real safety questions: ask once more, clearly.
                answer = ask_model(
                    "This IS a fire safety question about the drill. Answer it helpfully in 2 to 4 sentences "
                    "using the SAFETY MANUAL: " + fixed, context)
                if REFUSAL.lower().rstrip(".") in answer.lower():
                    answer = FALLBACK_SAFETY   # never refuse a real safety question
        except urllib.error.URLError as e:
            log(f"ERROR: Ollama not reachable: {e}")
            return self.send_json(502, "The AI model is not running. Open Ollama and try again.")
        except Exception as e:
            log(f"ERROR: {e!r}")
            return self.send_json(502, "The AI model could not answer right now.")

        if not answer:
            answer = "I don't know. Please ask your safety officer."
        answer = shorten(answer)
        # Safety net: an electrical-fire answer must always warn against water.
        if re.search(r"electric", fixed, re.I) and re.search(r"co2|powder|extinguisher", answer, re.I) \
                and "water" not in answer.lower():
            answer = answer.rstrip() + " Never use water on an electrical fire: it conducts electricity."
        log(f"Answer:   {answer}   ({time.time() - started:.1f} s)")
        self.send_json(200, answer)

    def log_message(self, fmt, *args):
        pass  # keep the Terminal clean; questions and answers are printed above


def this_mac_ip():
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("8.8.8.8", 80))
        ip = s.getsockname()[0]
        s.close()
        return ip
    except OSError:
        return "127.0.0.1"


if __name__ == "__main__":
    print("Loading the AI model (first time can take ~20 s)...")
    try:
        ask_model("Say ready.", FALLBACK_RULES)
        print("Model ready.")
    except Exception:
        print("WARNING: could not reach Ollama. Open the Ollama app, then restart this server.")
    ip = this_mac_ip()
    print()
    print("Fire Safety AI server is running.")
    print(f"  In Unity, set Backend Url to:  http://{ip}:{PORT}/ask")
    print(f"  Test in the Unity editor with: http://localhost:{PORT}/ask")
    print(f"  Trainer view (records of every run): http://{ip}:{PORT}/trainer")
    print("Press Ctrl + C to stop.")
    # Threading: a browser tab (the trainer page) keeps idle connections open; with a one-at-a-time server
    # the headset's question would wait behind them and time out.
    ThreadingHTTPServer.daemon_threads = True
    ThreadingHTTPServer((HOST, PORT), FireHandler).serve_forever()
