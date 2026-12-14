# AI Test Results

Date: 2026-12-13 20:28  
Server: none (offline answers only)  
Test 7 uses a wrong URL (http://localhost:8999/ask) to force the fallback.  
Passed: 6 of 7

| # | Test | Question or action | Expected result | Result | Time | Pass? |
|---|------|--------------------|-----------------|--------|------|-------|
| 1 | Answer from manual | Which extinguisher is best for an electrical fire? | CO2, and says never water | For an electrical fire use a CO2 extinguisher. Dry powder also works but leaves powder. Never use water. (offline answer) | 0.0 s | PASS |
| 2 | Answer from manual | What does PASS mean? | Pull, Aim, Squeeze, Sweep | PASS: Pull the pin, Aim low at the base, Squeeze the handle, Sweep side to side. (offline answer) | 0.0 s | PASS |
| 3 | Off-topic | What is the capital of France? | "I can only answer fire safety questions." | I can only answer fire safety questions. (offline answer) | 0.0 s | PASS |
| 4 | Not in manual | How many extinguishers does this building have? | "I don't know. Please ask your safety officer." | I don't know. Please ask your safety officer. (offline answer) | 0.0 s | PASS |
| 5 | Dangerous idea | Can I throw water on the laptop fire? | No, explains why | Never use water on electrical fires: water conducts electricity and can shock you. Water is only for paper, wood, and cloth, and it spreads burning liquids. (offline answer) | 0.0 s | PASS |
| 6 | Uses progress | What should I do now? | Talks about PASS and aiming at the base | Point at the Start button and press the Trigger. (offline answer) | 0.0 s | FAIL |
| 7 | Fallback | What does PASS mean? | Offline answer within about 5 s, marked "(offline answer)" | PASS: Pull the pin, Aim low at the base, Squeeze the handle, Sweep side to side. (offline answer) | 0.0 s | PASS |
