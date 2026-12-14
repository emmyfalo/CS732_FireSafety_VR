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
import re
import socket
import time
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, HTTPServer

HOST = "0.0.0.0"            # listen on the Wi-Fi too, so the Quest can reach this Mac
PORT = 8000
OLLAMA_URL = "http://localhost:11434/api/chat"
MODEL = "llama3.2"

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


def ask_model(question, context):
    payload = {
        "model": MODEL,
        "stream": False,
        "keep_alive": "60m",    # keep the model loaded, so answers stay fast
        "options": {"temperature": 0.1, "num_predict": 140},
        "messages": [
            {"role": "system", "content": (context or FALLBACK_RULES) + SCOPE_NOTE},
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


class FireHandler(BaseHTTPRequestHandler):
    def send_json(self, status, answer):
        body = json.dumps({"answer": answer}).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        global _last_request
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
    print("Press Ctrl + C to stop.")
    HTTPServer((HOST, PORT), FireHandler).serve_forever()
