# 배경음악 다듬기 (원본 mp3 → Assets/Audio/*.ogg)
#  - 타이틀: 앞 100초, 처음 1초 페이드인 / 끝 4초 페이드아웃 (Unity 에서 반복 재생)
#  - 플레이: 끊김 없는 반복용. 시작점 A 와 비슷하게 들리는 끝점 B 를 찾아, 끝(B 이후 2.5초)을 처음에 겹쳐 이음매를 없앤다
#  - 엔딩: 엔딩 컷신 길이(약 17초)에 맞춰 앞 22초, 끝 5초 페이드아웃
import numpy as np, subprocess, sys, os
SR = 48000
here = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(here, "bgm_original")
DST = os.path.join(here, "..", "Assets", "Audio")

def load(name):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(SRC, name), "-ac", "2", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).reshape(-1, 2).copy()

def save(name, x):
    x = np.clip(x, -1, 1).astype(np.float32)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "5", os.path.join(DST, name)], input=x.tobytes(), check=True)
    print("saved", name, round(len(x) / SR, 1), "s")

def fade(x, fin, fout):
    n = len(x); a = int(fin * SR); b = int(fout * SR)
    if a: x[:a] *= np.linspace(0, 1, a)[:, None]
    if b: x[n - b:] *= np.linspace(1, 0, b)[:, None] ** 1.5
    return x

def spectrum(x, t, length=1.0):
    seg = x[int(t * SR):int((t + length) * SR)].mean(axis=1)
    s = np.abs(np.fft.rfft(seg * np.hanning(len(seg))))[:4000]
    return s / (np.linalg.norm(s) + 1e-9)

# 타이틀
t = load("bgm_title.mp3")
save("bgm_title.ogg", fade(t[:100 * SR].copy(), 1.0, 4.0))

# 플레이: A = 10초, B 는 100~140초 사이에서 A 와 가장 비슷한 곳 (0.05초 단위)
p = load("bgm_play.mp3")
A = 10.0; X = 2.5
ref = np.concatenate([spectrum(p, A + k * 0.5) for k in range(4)])
best, bestB = -1, None
for B in np.arange(100.0, 140.0, 0.05):
    cand = np.concatenate([spectrum(p, B + k * 0.5) for k in range(4)])
    score = float(ref @ cand)
    if score > best: best, bestB = score, B
a, b, xs = int(A * SR), int(bestB * SR), int(X * SR)
loop = p[a:b].copy()
w = np.linspace(0, 1, xs)[:, None]
loop[:xs] = p[a:a + xs] * np.sqrt(w) + p[b:b + xs] * np.sqrt(1 - w)   # 끝 → 처음 이어 붙이기 (에너지 보존 크로스페이드)
print("play loop", A, "->", round(bestB, 2), "similarity", round(best, 3))
save("bgm_play.ogg", loop)

# 엔딩
e = load("bgm_ending.mp3")
save("bgm_ending.ogg", fade(e[:22 * SR].copy(), 0.3, 5.0))

# 스테이지 5 (GC) 전용: Suno 로 만든 "Server Room Chase" (bgm_original/bgm_gc.mp3, 140bpm)
#  분석: 템포는 끝까지 140 으로 같지만, 0~27초는 점점 고조되는 인트로, 약 27초에 드럼이 들어온 뒤
#        110초 무렵까지는 음량이 일정하고, 그 뒤로는 소리가 커지고 리듬이 촘촘해진다
#  → 드럼이 들어오는 순간부터 정확히 32마디(54.9초)만 잘라, 마디에 맞춰 끊김 없이 반복한다
c = load("bgm_gc.mp3")
mono = c.mean(axis=1)
hop = 256
energy = np.array([np.sum(mono[k:k + hop] ** 2) for k in range(int(26.0 * SR), int(29.0 * SR), hop)])
onset = np.maximum(0, np.diff(np.log(energy + 1e-9)))
t0 = 26.0 + (np.argmax(onset) + 1) * hop / SR - 0.02             # 드럼이 들어오는 순간 (조금 앞에서)
bar = 60 / 140 * 4
B0 = t0 + 32 * bar
ref = np.concatenate([spectrum(c, t0 + k * 0.25, 0.25) for k in range(4)])
best, bestB = -1, B0
for B in np.arange(B0 - 0.12, B0 + 0.12, 0.002):                # 마디 끝 근처에서 가장 비슷하게 들리는 지점
    score = float(ref @ np.concatenate([spectrum(c, B + k * 0.25, 0.25) for k in range(4)]))
    if score > best: best, bestB = score, B
a, b, xs = int(t0 * SR), int(bestB * SR), int(0.25 * SR)
loop = c[a:b].copy()
w = np.linspace(0, 1, xs)[:, None]
loop[:xs] = c[a:a + xs] * np.sqrt(w) + c[b:b + xs] * np.sqrt(1 - w)
print("gc loop", round(t0, 3), "->", round(bestB, 3), "similarity", round(best, 3))
save("bgm_gc.ogg", loop * 0.9)

# 엔딩 (어두운 버전): Suno 로 만든 "Afterimage" (bgm_original/bgm_ending_dark.mp3, 3분 39초)
#  분석: 앞 64초가 가장 조용하고 일정하다 (4초 평균 -14 ~ -16 dB). 뒤로 갈수록 커진다
#  → 앞 40초만 쓴다. 볼륨 +6 dB. 0.5초 페이드인, 마지막 6초 페이드아웃 (엔딩 컷신 약 22초 + Enter 를 안 누르고 기다리는 경우 여유)
d = load("bgm_ending_dark.mp3")
d = d[:40 * SR].copy() * 2.0                      # +6 dB (엔딩에서 잘 안 들린다는 피드백)
d = np.tanh(d / 0.89) * 0.89                      # 부드럽게 눌러 찢어지지 않게 (ffmpeg alimiter 대신)
save("bgm_ending_dark.ogg", fade(d, 0.5, 6.0))
