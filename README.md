# VR Fire Safety Training

A five-minute office fire drill for the Meta Quest 3, with an AI safety officer called Salem.
CS 732 Virtual Reality final project, King Abdulaziz University, December 2026.

**Team:** Emtethal Alafghani, Asaeyl Alahmadi, Suzan Jastaniah
**Instructor:** Prof. Wadee Alhalabi

![Salem, the virtual safety officer](Docs/Screenshots/salem.jpg)

## The scenario

Most people learn fire safety from a talk or a video and never hold a real extinguisher. In this drill the trainee is an employee in a small office:

1. **Quiz before:** six questions and a confidence rating from 1 to 5.
2. **Inspect:** find four fire hazards (an overloaded power strip, boxes blocking Exit B, a kettle beside papers, and an incense burner next to perfume).
3. **Raise the alarm:** a fire starts. Each run picks one of three fire types: electrical, paper in the waste bin, or burning liquid.
4. **Choose:** pick CO₂, dry powder or water. The right answer depends on the fire, and the extinguishers swap places every run.
5. **PASS:** pull the pin, aim at the base, squeeze and sweep. If the trainee hesitates, the fire spreads.
6. **Evacuate:** warn a coworker who can't hear the alarm, then leave through Exit A during a power cut while smoke fills the room.
7. **Quiz after and report:** the same six questions, then a score, every mistake explained, and the before and after results.

Every finished run is also saved on a trainer page on the laptop, with a CSV download. The whole drill runs in English or Arabic, with spoken instructions.

| | |
|---|---|
| ![Kettle fire](Docs/Screenshots/kettle_fire.jpg) | ![Coworker to warn](Docs/Screenshots/coworker.jpg) |
| ![Assembly point](Docs/Screenshots/assembly_point.jpg) | ![Final report](Docs/Screenshots/final_report.jpg) |

## Requirements

- Unity **6000.6.6f1** (Unity 6.6) with Android Build Support
- Universal Render Pipeline, OpenXR (Meta Quest feature group), XR Interaction Toolkit **3.6.1**
- Meta Quest 3 (Quest 2 should also work), in developer mode
- For the AI: a Mac or PC on the same Wi-Fi as the headset, with Python 3 and [Ollama](https://ollama.com) running `llama3.2`

## Open and run

1. Clone the repository and open the folder in Unity Hub with Unity 6000.6.6f1.
2. Open `Assets/Scenes/FireTraining.unity`.
3. **In the editor:** press Play. The XR Device Simulator lets you move without a headset. The `CS732 → Fire Type` menu forces one fire type for testing.
4. **On the Quest 3:** File → Build Settings → Android, connect the headset, then Build and Run.

### Start the AI server (optional)

```
ollama pull llama3.2
cd LocalBackend
python3 fire_server.py
```

The server prints its address, for example `http://192.168.8.12:8000`. Put `<address>/ask` in the **Backend Url** field of the AIInstructor component. Open `<address>/trainer` in a browser to see every run. If the server is off, the app still answers from its offline FAQ.

The fire extinguisher model comes from the Unity Asset Store and is not in this repository. Import "Fire Extinguisher Realistic" by AK STUDIO ART, or the extinguishers will be missing.

## Controls (Quest 3)

| Action | Controller |
|---|---|
| Point at objects and buttons | Aim the controller ray |
| Select a hazard, press the alarm, grab an extinguisher, warn the coworker | Grip |
| Press a panel button, pull the pin, spray | Trigger |
| Move | Thumbstick forward to teleport, left stick for smooth movement |
| Turn | Right stick (snap turn) |
| Ask Salem a question | Point at the box under the AI panel to open the VR keyboard, then press Enter |

## AI design

Salem is a hybrid instructor:

- **Suggested questions:** six buttons with fixed answers from our safety manual. They answer instantly and need no network.
- **Typed questions:** sent to `fire_server.py` on the laptop. The server asks `llama3.2` through Ollama, along with:
  - the safety rules;
  - the manual (`Assets/Resources/TrainingContent.json`);
  - the trainee's current step and mistakes.
- **Reading answers aloud:** Salem speaks each answer with the Mac's text-to-speech.
- **Fallback:** if the server doesn't answer within 15 seconds, the app answers from the offline FAQ and marks the answer "(offline answer)".
- **No secrets:** there are no API keys anywhere. The model runs locally.

## Testing

- **Headset:** we fixed more than 20 problems that only appeared in the headset (full list in the report, Section 5.1).
- **AI:** all seven test cases passed in the headset (report, Section 5.3). `AI_Test_Results.md` is an earlier automatic run in the editor with the server off. Test 6 failed there because the training hadn't started yet.
- **User testing:** three testers used an earlier version. Their main finding was that people skip reading, so we added spoken instructions.
- **Records:** all 10 finished drills by 5 people (5 in English, 5 in Arabic, all three fire types).

  | Measure | Result |
  |---|---|
  | Average score | 82/100 |
  | Quiz, before → after | 4.0 → 5.4 out of 6 |
  | Confidence, before → after | 3.4 → 4.8 out of 5 |
  | Runs where the coworker was warned | 100% |
  | Frame rate | Steady 72 FPS, with 0–0.1% slow frames |

  Every run: [Docs/Screenshots/records_table.png](Docs/Screenshots/records_table.png) (outside testers shown as Tester 1–3).

## Known limitations

- **One room:** there is only one office, and each run trains one fire type. A full training mode would cover all three types.
- **Simple extinguishers:** no weight or pressure gauge.
- **Small AI model:** the most important questions have fixed answers.
- **Same Wi-Fi:** the headset and the laptop must be on the same network.
- **Not certified training:** this is a training aid and does not replace certified fire safety training.

## Team contributions

- **Emtethal Alafghani:** Part 1, room and XR:
  - the Unity project, OpenXR, the XR rig, the office, the fire, the extinguishers and the panels;
  - headset testing and fixes;
  - on `feature/realism`: the fire types, the coworker, the power cut, Salem, Arabic, the quizzes, the trainer page, the frame-rate records and the Blender incense burner.
- **Asaeyl Alahmadi:** Part 2, training logic. Eight scripts: TrainingManager, TrainingUI, HazardSpot, FireAlarmCallPoint, Extinguisher, ExtinguisherPin, FireController and ZoneCheck.
- **Suzan Jastaniah:** Part 3, the AI instructor:
  - the safety manual (`TrainingContent.json`) and the AIInstructor script;
  - the offline fallback and the local AI server;
  - the AI test tools.

## Folders

| Folder | Contents |
|---|---|
| `Assets/Scripts/Logic` | Training logic and realism scripts |
| `Assets/Scripts/AI` | AI instructor |
| `Assets/Editor` | Editor menus (fire type, Salem spot, AI tests) |
| `Assets/Resources` | Safety manual, voice lines, fonts, models |
| `LocalBackend` | AI and trainer server (`fire_server.py`) |
| `Blender` | Incense burner model and script |
| `Tools` | Voice line generator |
| `Docs/Screenshots`, `Demo` | Screenshots |

## Credits

See [Credits.md](Credits.md). All third-party models, textures and sounds are CC0, except the Asset Store extinguisher, which is not included. The Arabic font is under the SIL Open Font License.
