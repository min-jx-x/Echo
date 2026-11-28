# AI 효과음 다듬기 (원본은 RawAudio, 결과는 Assets/Audio)
#  - 앞쪽 빈 구간을 잘라 누르자마자 소리가 나게 / 볼륨(최대치) 맞추기 / 끝을 살짝 줄여 "틱" 소리 방지
#  - 3D 로 재생하는 코어 소리는 모노로 (스테레오는 방향 표현이 부정확해진다)
#  - 반복 재생 소리(loop)는 자르지 않는다 (이음매 유지)
# 사용: python3 RawAudio/process_audio.py
import os, wave, numpy as np

SETTINGS = {  # 이름: (목표 최대 볼륨, 모노, 반복)
    'clap': (0.9, False, False), 'footstep': (0.7, False, False),
    'core_ping': (0.8, True, False), 'core_hum': (0.6, True, True), 'core_corrupt': (0.6, True, True),
    'gc_warning': (0.7, False, False), 'glass_break': (0.9, False, False),
    'crash': (0.8, False, False), 'build_success': (0.8, False, False),
    'pickup': (0.8, False, False), 'door_open': (0.8, False, False), 'overload': (0.8, False, False),
    'freeze': (0.7, False, False), 'gate': (0.7, True, False), 'reflector_turn': (0.6, True, False),
}

def load(p):
    w = wave.open(p); sr = w.getframerate(); ch = w.getnchannels(); n = w.getnframes()
    d = np.frombuffer(w.readframes(n), dtype=np.int16).astype(float) / 32768
    return d.reshape(-1, ch), sr

def save(p, d, sr):
    d = np.clip(d, -1, 1)
    w = wave.open(p, 'wb'); w.setnchannels(d.shape[1]); w.setsampwidth(2); w.setframerate(sr)
    w.writeframes((d * 32767).astype(np.int16).tobytes()); w.close()

def add_room_reverb(d, sr, seconds, wet):
    # 인공 잔향: 서서히 작아지는 잡음(= 방의 반사음 덩어리)을 소리에 겹친다 (합성곱)
    # 초반 반사음 몇 개 + 뒤로 갈수록 고음이 먼저 사라지는 꼬리 → 넓고 단단한 방 느낌
    rng = np.random.default_rng(4058)
    n = int(sr * seconds)
    t = np.arange(n) / sr
    ir = rng.standard_normal(n) * np.exp(-t * 6.9 / seconds)          # 약 seconds 동안 60dB 감쇠
    ir = lowpass(ir[:, None], sr, 2500)[:, 0]
    for delay, gain in [(0.023, 0.5), (0.041, 0.35), (0.067, 0.25)]:   # 초반 반사음 (가까운 벽)
        ir[int(sr * delay)] += gain * np.abs(ir).max() * 4
    ir /= np.abs(ir).sum() ** 0.5 * 4
    out = np.zeros((len(d) + n - 1, d.shape[1]))
    for c in range(d.shape[1]):
        w = np.convolve(d[:, c], ir)
        out[:, c] = w * wet
        out[:len(d), c] += d[:, c]
    f = int(sr * 0.05); out[-f:] *= np.linspace(1, 0, f)[:, None]
    return out

def lowpass(d, sr, cutoff):
    # 고음 깎기: cutoff 위의 주파수를 부드럽게 줄인다 (날카로움 완화)
    spec = np.fft.rfft(d, axis=0); f = np.fft.rfftfreq(len(d), 1 / sr)
    gain = 1 / np.sqrt(1 + (f / cutoff) ** 4)
    return np.fft.irfft(spec * gain[:, None], n=len(d), axis=0)

for name, (peak, mono, loop) in SETTINGS.items():
    src = 'RawAudio/%s.wav' % name
    if not os.path.exists(src):
        continue
    d, sr = load(src)
    if mono:
        d = d.mean(1, keepdims=True)
    if not loop:
        a = np.abs(d).max(1)
        idx = np.where(a > a.max() * 0.05)[0]
        # 여운이 중요한 소리(유리, 크래시, 성공음)는 뒤를 자르지 않고 앞만 자른다
        end = len(d) if name in ('glass_break', 'crash', 'build_success', 'clap', 'pickup', 'door_open', 'overload', 'freeze', 'gate') else min(len(d), idx[-1] + int(sr * 0.03))
        d = d[max(0, idx[0] - int(sr * 0.003)): end]
        f = int(sr * 0.008)
        d[-f:] *= np.linspace(1, 0, f)[:, None]
    if name == 'clap':
        d = add_room_reverb(d, sr, seconds=1.4, wet=1.8)  # 빈 콘크리트 방에 울리는 잔향 (뚝 끊기지 않게)
    if name == 'crash':
        d = lowpass(d, sr, 3000)                       # 귀를 찌르는 고음 완화
        fin = int(sr * 0.02); d[:fin] *= np.linspace(0, 1, fin)[:, None]  # 시작이 갑자기 터지지 않게
    if name == 'core_corrupt':
        # 가짜 코어 = 진짜 코어 웅웅 소리 + 지직거림 (비슷하지만 "깨진" 소리. 너무 다르면 퍼즐이 쉬워진다)
        hum, _ = load('RawAudio/core_hum.wav'); hum = hum.mean(1, keepdims=True)
        hum = hum / np.abs(hum).max(); static = d / np.abs(d).max()
        m = min(len(hum), len(static))
        d = hum[:m] * 0.8 + static[:m] * 0.35
    d = d * (peak / np.abs(d).max())
    save('Assets/Audio/%s.wav' % name, d, sr)
    print('%s: %.2fs, %dch' % (name, len(d) / sr, d.shape[1]))

# 발 구르기 / 손가락 튕기기 (ElevenLabs, 11/28): 허밍·휘파람 대체
#  - 원본 RawAudio/stomp.wav, snap.wav (이미 앞 무음 없음, 0.49초)
#  - stomp: 원본이 작고(최대 0.08) 가벼워서 180Hz 아래를 2.5배 키운 뒤 최대 0.95로
#  - snap: 최대 0.8로. 둘 다 끝 0.03초 페이드아웃

# GC 경보 / 드론 비행음 (ElevenLabs, 11/28)
#  - gc_alarm: 데이터 3개를 모으면 시작되는 몰아붙이기 구간 신호. 앞 무음·끝 무음 자르고 최대 0.85, 끝 0.3초 페이드
#  - drone: GC 드론 비행음 (3D 반복 재생). 모노, 끝 0.3초를 처음에 겹쳐 이음매 없는 반복, 최대 0.6 (원본이 아주 작았음)
# 11/28 교체: drone (ElevenLabs, 묵직한 부양 기계/스캐너 프롬프트, 원본 RawAudio/drone.wav, 예전 모터음은 drone_v1_motorhum.wav)
#           모노, 끝 0.4초를 처음에 겹쳐 반복, 최대 0.6
#         gc_delete (ElevenLabs, 원본 RawAudio/gc_delete_elevenlabs.wav. 예전 코드 합성 버전을 대체)
#           앞뒤 무음 자르기, 최대 0.85, 끝 0.05초 페이드
