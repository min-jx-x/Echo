# 코드로 합성한 연출 효과음 → Assets/Audio
#  - story_type.wav : 글자가 찍힐 때 작은 타자 소리
#  - story_next.wav : Enter 로 다음 줄 넘길 때 "삑"
#  - land_thud.wav  : 스테이지 0 시작, 게임 속으로 떨어져 "쿵"
import wave, numpy as np, os
SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Audio")
rng = np.random.default_rng(11)

def save(name, x, peak=0.8):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    with wave.open(os.path.join(OUT, name), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes((x * 32767).astype(np.int16).tobytes())
    print("saved", name)

def onepole(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR); y = np.zeros_like(x); acc = 0.0
    for i in range(len(x)):
        acc = (1 - a) * x[i] + a * acc; y[i] = acc
    return y

t = np.arange(int(SR * 0.035)) / SR
tick = onepole(rng.standard_normal(len(t)), 4000) * np.exp(-t / 0.006) + 0.3 * np.sin(2 * np.pi * 1800 * t) * np.exp(-t / 0.004)
save("story_type.wav", tick, 0.5)

t = np.arange(int(SR * 0.16)) / SR
f = np.where(t < 0.06, 660, 990)
blip = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / 0.07)
blip[:200] *= np.linspace(0, 1, 200)
save("story_next.wav", blip, 0.6)

t = np.arange(int(SR * 1.0)) / SR
freq = 40 + 70 * np.exp(-t / 0.08)                     # 110Hz → 40Hz 로 떨어지는 저음
body = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t / 0.28)
hit = onepole(rng.standard_normal(len(t)), 900) * np.exp(-t / 0.03) * 0.8
rumble = onepole(rng.standard_normal(len(t)), 120) * np.exp(-t / 0.5) * 0.6
save("land_thud.wav", body + hit + rumble, 0.9)

# ---- 추가 (2차 피드백) ----
#  - fall_whoosh.wav : 구덩이에 떨어질 때 "휘이익" (높은 바람 소리가 아래로 멀어진다)
#  - drop_whoosh.wav : 스테이지 0, 게임 속으로 빨려 떨어질 때 점점 커지는 바람 + 내려가는 음
#  - ui_start.wav    : 타이틀에서 Enter, 시작 차임 (도-미-솔-도)
def bandnoise(n, lo, hi):
    return onepole(rng.standard_normal(n), hi) - onepole(rng.standard_normal(n), lo) * 0.5

t = np.arange(int(SR * 1.1)) / SR
cut = 3000 * np.exp(-t / 0.35) + 200                       # 바람 소리의 밝기가 점점 어두워진다
wind = np.zeros_like(t); acc = 0.0; noise = rng.standard_normal(len(t))
for i in range(len(t)):
    a = np.exp(-2 * np.pi * cut[i] / SR); acc = (1 - a) * noise[i] + a * acc; wind[i] = acc
tone = np.sin(2 * np.pi * np.cumsum(700 * np.exp(-t / 0.4) + 90) / SR) * 0.25
env = np.minimum(1, t / 0.05) * np.exp(-t / 0.45)
save("fall_whoosh.wav", (wind * 2 + tone) * env, 0.75)

t = np.arange(int(SR * 1.3)) / SR
cut = 300 + 4000 * (t / t[-1]) ** 2                        # 떨어질수록 바람이 거세진다
wind = np.zeros_like(t); acc = 0.0; noise = rng.standard_normal(len(t))
for i in range(len(t)):
    a = np.exp(-2 * np.pi * cut[i] / SR); acc = (1 - a) * noise[i] + a * acc; wind[i] = acc
sweep = np.sin(2 * np.pi * np.cumsum(420 - 300 * (t / t[-1])) / SR) * 0.3 * (t / t[-1])
env = (t / t[-1]) ** 1.6
save("drop_whoosh.wav", (wind * 2.5 + sweep) * env, 0.8)

notes = [523.25, 659.25, 783.99, 1046.5]
L = int(SR * 1.4); x = np.zeros(L)
for k, f in enumerate(notes):
    s0 = int(SR * 0.09 * k); tt = np.arange(L - s0) / SR
    x[s0:] += (np.sin(2 * np.pi * f * tt) + 0.3 * np.sin(2 * np.pi * 2 * f * tt)) * np.exp(-tt / 0.5) * (0.8 if k < 3 else 1)
save("ui_start.wav", x, 0.6)

# ---- 3차 피드백: Enter 소리가 너무 밝다 → 낮고 차분하게 (위에서 만든 파일을 덮어쓴다) ----
#  - story_next.wav : 낮은 "톡" (180Hz 가 살짝 내려가며 짧게 + 둔탁한 클릭)
#  - ui_start.wav   : 어두운 "우웅" (낮은 단조 화음이 부풀었다 사라짐 + 바람)
t = np.arange(int(SR * 0.14)) / SR
tock = np.sin(2 * np.pi * np.cumsum(180 - 50 * (t / t[-1])) / SR) * np.exp(-t / 0.035)
tock += onepole(rng.standard_normal(len(t)), 1200) * np.exp(-t / 0.006) * 0.5
tock[:60] *= np.linspace(0, 1, 60)
save("story_next.wav", tock, 0.55)

t = np.arange(int(SR * 1.6)) / SR
swell = np.minimum(1, t / 0.35) * np.exp(-np.maximum(0, t - 0.35) / 0.45)
chord = sum(np.sin(2 * np.pi * f * t + k) for k, f in enumerate([110.0, 130.81, 164.81, 55.0]))
air = onepole(rng.standard_normal(len(t)), 700) * 0.6
save("ui_start.wav", onepole((chord * 0.5 + air) * swell, 2500), 0.6)

# ---- 4차: 빠진 피드백 소리 ----
#  - jump_land.wav : 점프 착지 "툭" (짧고 낮게)
#  - gc_delete.wav : GC 에게 삭제됨 (디지털 소리가 깨지며 아래로 꺼진다)
t = np.arange(int(SR * 0.18)) / SR
land = np.sin(2 * np.pi * np.cumsum(120 - 50 * (t / t[-1])) / SR) * np.exp(-t / 0.04)
land += onepole(rng.standard_normal(len(t)), 900) * np.exp(-t / 0.012) * 0.6
save("jump_land.wav", land, 0.5)

t = np.arange(int(SR * 1.1)) / SR
f = 900 * np.exp(-t / 0.35) + 60
tone = np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * 0.5            # 거친 사각파
steps = (np.floor(t * 40) % 2) * 2 - 1                                  # 지지직 끊김
crush = np.round(tone * 6) / 6 * (0.6 + 0.4 * steps)
noise = onepole(rng.standard_normal(len(t)), 3000) * 0.4
save("gc_delete.wav", onepole((crush + noise) * np.exp(-t / 0.45), 4000), 0.6)

# ---- 5차: GC 경고음이 너무 높고 날카로워 귀가 아프다 → 낮고 둥근 "둥" 펄스 ----
t = np.arange(int(SR * 0.22)) / SR
pulse = np.sin(2 * np.pi * np.cumsum(260 - 80 * (t / t[-1])) / SR) * np.exp(-t / 0.06)
pulse += 0.4 * np.sin(2 * np.pi * 130 * t) * np.exp(-t / 0.08)
pulse[:120] *= np.linspace(0, 1, 120)
save("gc_pulse.wav", onepole(pulse, 1500), 0.55)

# ---- 6차: 4단계 소리 3종을 "손뼉 높낮이" 대신 실제로 다른 소리로 (손뼉이 어떻게 저음·고음이 되냐는 피드백) ----
#  - hum.wav     : 낮게 "음~" 하는 허밍 (저음, 칸막이를 통과)
#  - whistle.wav : 휘파람 "휘익" (고음, 유리를 깬다)
t = np.arange(int(SR * 1.0)) / SR
f0 = 125 * (1 + 0.012 * np.sin(2 * np.pi * 5 * t))                     # 살짝 떨리는 목소리
phase = 2 * np.pi * np.cumsum(f0) / SR
voice = sum((1.0 / k) * np.sin(k * phase) for k in range(1, 14))       # 배음이 많은 성대 소리
hum = onepole(onepole(voice, 700), 900)                                 # 입을 다문 "음" 처럼 둥글게
env = np.minimum(1, t / 0.08) * np.minimum(1, (t[-1] - t) / 0.25)
save("hum.wav", hum * env, 0.7)

t = np.arange(int(SR * 0.75)) / SR
f = 1700 + 500 * np.minimum(1, t / 0.18) + 30 * np.sin(2 * np.pi * 6 * t)  # 올라가며 떨리는 휘파람
tone = np.sin(2 * np.pi * np.cumsum(f) / SR)
breath = (onepole(rng.standard_normal(len(t)), 6000) - onepole(rng.standard_normal(len(t)), 1500)) * 0.12
env = np.minimum(1, t / 0.05) * np.minimum(1, (t[-1] - t) / 0.2)
save("whistle.wav", (tone + breath) * env, 0.55)
