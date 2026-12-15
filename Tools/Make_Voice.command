#!/bin/bash
# Double-click to make the voice instructions with the Mac's built-in voices.
# Arabic -> v01..v13, English -> e01..e13, saved in Assets/Resources/Voice (Unity picks them up).
TOOLS="$(cd "$(dirname "$0")" && pwd)"
cd "$TOOLS/../Assets/Resources/Voice" || exit 1

AR_VOICE="Majed"      # Arabic  -> v01..v13
EN_VOICE="Daniel"     # English -> e01..e13 (a male voice: it is Salem speaking)
say -v '?' | grep -q "^Daniel " || { echo "Daniel is not installed, using Samantha."; EN_VOICE="Samantha"; }

ar=(
"مرحبًا، أنا سالم، مسؤول السلامة. أهلًا بك في تدريب السلامة من الحرائق. اضغط على زر بدء التدريب."
"الخطوة الأولى: الفحص. ابحث عن أربعة مخاطر حريق في المكتب، وأشِر إلى كل واحد واضغط الزر الجانبي."
"حريق! اضغط زر إنذار الحريق الأحمر بجانب المخرج إيه، الآن."
"أحسنت. إطلاق الإنذار أولًا ينبّه كل من في المبنى."
"الخطوة الثالثة: اختر الطفاية المناسبة لحريق كهربائي."
"الخطوة الرابعة: اسحب المسمار، صوّب على قاعدة النار، اضغط، وحرّك يمينًا ويسارًا."
"خطأ! الماء يوصل الكهرباء. لا تستخدم الماء على حريق كهربائي أبدًا."
"أطلق الإنذار أولًا!"
"انطفأ الحريق. أحسنت!"
"الحريق كبير. توقّف عن المكافحة واخرج فورًا!"
"الخطوة الخامسة: اخرج من المخرج إيه إلى نقطة التجمع، وابقَ منخفضًا تحت الدخان. إذا كان ذلك آمنًا، ساعد الآخرين على الخروج، ولا تعرّض نفسك للخطر."
"الصناديق تسدّ هذا المخرج. استخدم المخرج إيه."
"وصلت إلى نقطة التجمع. أحسنت، هذا تقريرك."
)
en=(
"Hi, I'm Salem, your safety officer. Welcome to the fire safety training. Press Start Training."
"Step one: inspection. Find four fire hazards in the office. Point at each one and press Grip."
"Fire! Press the red fire alarm button next to Exit A, now."
"Well done. Raising the alarm first warns everyone in the building."
"Step three: choose the right extinguisher for an electrical fire."
"Step four: pull the pin, aim at the base of the fire, squeeze, and sweep from side to side."
"Wrong! Water conducts electricity. Never use water on an electrical fire."
"Raise the alarm first!"
"The fire is out. Well done!"
"The fire is too big. Stop fighting it and get out now!"
"Step five: leave through Exit A to the assembly point, and stay low under the smoke. If it is safe, help others get out too, but never put yourself in danger."
"Boxes are blocking this exit. Use Exit A."
"You reached the assembly point. Well done. Here is your report."
)

for i in $(seq 0 12); do
  n=$(printf "%02d" $((i+1)))
  [ -n "$AR_VOICE" ] && say -v "$AR_VOICE" -r 185 -o "v$n.aiff" "${ar[$i]}"
  say -v "$EN_VOICE" -r 170 -o "e$n.aiff" "${en[$i]}"
  echo "made $n"
done
echo "Step instructions done. Now the messages, hazard explanations and AI answers..."
python3 "$TOOLS/make_voice_lines.py"
echo "Done. Switch back to Unity so it imports the files."
