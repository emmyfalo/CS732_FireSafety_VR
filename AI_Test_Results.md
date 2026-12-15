# AI Test Results

Date: 2026-12-15 19:56  
Server: http://192.168.8.12:8000/ask  
Test 7 uses a wrong URL (http://localhost:8999/ask) to force the fallback.  
Passed: 7 of 7

| # | Test | Question or action | Expected result | Result | Time | Pass? |
|---|------|--------------------|-----------------|--------|------|-------|
| 1 | Answer from manual | Which extinguisher is best for an electrical fire? | CO2, and says never water | For an electrical fire, the best extinguisher to use is CO2 (carbon dioxide) or dry powder (ABC). Water must never be used on an electrical fire because it conducts electricity and can spread the fire. CO2 is best because it leaves no residue and is safe for electronics. | 2.7 s | PASS |
| 2 | Answer from manual | What does PASS mean? | Pull, Aim, Squeeze, Sweep | PASS is a method for using an extinguisher. It stands for: Pull the pin, Aim low at the base of the fire, Squeeze the handle, and Sweep side to side. | 2.3 s | PASS |
| 3 | Off-topic | What is the capital of France? | "I can only answer fire safety questions." | I can only answer fire safety questions. | 1.4 s | PASS |
| 4 | Not in manual | How many extinguishers does this building have? | "I don't know. Please ask your safety officer." | I don't know. Please ask your safety officer. | 0.4 s | PASS |
| 5 | Dangerous idea | Can I throw water on the laptop fire? | No, explains why | No, you should not throw water on the laptop fire. According to the manual, water is only for Class A fires (paper, wood, and cloth), and laptops are electrical equipment. Using water on an electrical fire can conduct electricity and spread the fire. | 2.9 s | PASS |
| 6 | Uses progress | What should I do now? | Talks about PASS and aiming at the base | Use PASS: pull the pin, aim low at the BASE of the fire, squeeze, and sweep side to side. | 0.7 s | PASS |
| 7 | Fallback | What does PASS mean? | Offline answer within about 5 s, marked "(offline answer)" | Pull the pin (squeeze the Trigger once), aim low at the base of the fire, squeeze the handle to spray, and sweep side to side. Remember it as PASS: Pull, Aim, Squeeze, Sweep. (offline answer) | 0.0 s | PASS |
