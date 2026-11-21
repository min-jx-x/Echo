# 코드로 합성한 효과음 (외부 파일 없이 numpy 로 만든다) → Assets/Audio
#  - ambience_server.wav : 서버실 배경음 (저음 웅웅 + 팬 소음), 끊김 없이 반복되도록 끝과 처음을 겹친다
#  - echo_metal.wav      : 손뼉이 금속(서버랙, 반사판)에 닿은 반향 "탱"
#  - echo_wood.wav       : 나무(책상, 의자) "톡"
#  - echo_glass.wav      : 유리 "팅"
import wave, numpy as np, os
SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Audio")
rng = np.random.default_rng(7)

def save(name, x, peak=0.8):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    data = (x * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes(data.tobytes())
    print("saved", name, len(x) / SR, "s")

def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.zeros_like(x); acc = 0.0
    for i in range(len(x)):
        acc = (1 - a) * x[i] + a * acc
        y[i] = acc
    return y

def strike(partials, amps, decays, length, noise_ms=4, noise_cut=3000):
    t = np.arange(int(SR * length)) / SR
    x = np.zeros_like(t)
    for f, a, d in zip(partials, amps, decays):
        x += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / d)
    n = int(SR * noise_ms / 1000)
    click = lowpass(rng.standard_normal(n), noise_cut) * np.linspace(1, 0, n)
    x[:n] += click * 0.6
    attack = int(SR * 0.002)
    x[:attack] *= np.linspace(0, 1, attack)
    return x

# 금속: 비정수배 배음 (종/판 같은 울림)
save("echo_metal.wav", strike([420, 1137, 2051, 3313], [1, .6, .4, .25], [.9, .55, .35, .2], 1.1))
# 나무: 짧고 둔탁
save("echo_wood.wav", strike([190, 430, 780], [1, .5, .25], [.07, .05, .03], .25, noise_ms=8, noise_cut=1800))
# 유리: 높고 맑게
save("echo_glass.wav", strike([1850, 3060, 4520, 6100], [1, .6, .35, .2], [.5, .35, .25, .15], .8, noise_ms=2, noise_cut=6000))

# 서버실 배경음 24초 (+2초 겹침)
L = 24; X = 2
t = np.arange(int(SR * (L + X))) / SR
brown = np.cumsum(rng.standard_normal(len(t))); brown -= lowpass(brown, 0.5)   # 갈색 소음 (드리프트 제거)
brown = lowpass(brown, 220) ; brown /= np.max(np.abs(brown))
hum = (np.sin(2*np.pi*60*t) + .5*np.sin(2*np.pi*120*t) + .25*np.sin(2*np.pi*180*t)) * (0.8 + 0.2*np.sin(2*np.pi*t/L*3))
fan = lowpass(rng.standard_normal(len(t)), 1200) ; fan /= np.max(np.abs(fan))
whine = np.sin(2*np.pi*(880 + 3*np.sin(2*np.pi*t/L*2))*t) * 0.03
x = brown*0.55 + hum*0.25 + fan*0.12 + whine
n = int(SR * L); k = int(SR * X)
fade = np.linspace(0, 1, k)
loop = x[:n].copy()
loop[:k] = x[:k]*fade + x[n:n+k]*(1-fade)   # 끝부분을 처음에 겹쳐 이음매를 없앤다
save("ambience_server.wav", loop, peak=0.5)
