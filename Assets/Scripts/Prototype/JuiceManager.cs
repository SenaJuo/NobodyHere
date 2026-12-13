using System.Collections.Generic;
using UnityEngine;

namespace NobodyHere.Prototype
{
    /// <summary>
    /// 외부 오디오/파티클 에셋 없이도 즉각적인 타격감을 제공하는 프로시저럴 사운드, 이펙트, 히트마커, 킬 로그 매니저.
    /// </summary>
    public class JuiceManager : MonoBehaviour
    {
        public static JuiceManager Instance { get; private set; }

        public float HitmarkerTimer { get; private set; }
        public bool HitmarkerIsKill { get; private set; }
        public float CameraShakeAmount { get; private set; }
        public List<string> KillFeed { get; } = new List<string>();

        private AudioSource _audioSource;
        private AudioClip _sfxGun;
        private AudioClip _sfxPunch;
        private AudioClip _sfxKick;
        private AudioClip _sfxEquip;
        private AudioClip _sfxHit;
        private AudioClip _sfxKill;

        private readonly List<float> _killFeedExpireTimes = new List<float>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _audioSource = gameObject.GetComponent<AudioSource>();
            if (_audioSource == null) _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;

            GenerateProceduralClips();
        }

        private void Update()
        {
            if (HitmarkerTimer > 0f)
            {
                HitmarkerTimer = Mathf.Max(0f, HitmarkerTimer - Time.deltaTime);
            }

            if (CameraShakeAmount > 0f)
            {
                CameraShakeAmount = Mathf.Max(0f, CameraShakeAmount - Time.deltaTime * 2.8f);
            }

            for (int i = _killFeedExpireTimes.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _killFeedExpireTimes[i])
                {
                    _killFeedExpireTimes.RemoveAt(i);
                    KillFeed.RemoveAt(i);
                }
            }
        }

        public void AddCameraShake(float amount)
        {
            CameraShakeAmount = Mathf.Clamp(CameraShakeAmount + amount, 0f, 0.55f);
        }

        public void TriggerHitmarker(bool isKill)
        {
            HitmarkerTimer = isKill ? 0.28f : 0.16f;
            HitmarkerIsKill = isKill;
            PlayOneShot(isKill ? _sfxKill : _sfxHit, isKill ? 0.65f : 0.45f);
        }

        public void PushKillFeed(string killerName, string weaponLabel, string victimName)
        {
            string entry = string.IsNullOrEmpty(killerName)
                ? $"{victimName} [{weaponLabel}] 탈락"
                : $"{killerName}  [{weaponLabel}]  {victimName}";

            KillFeed.Add(entry);
            _killFeedExpireTimes.Add(Time.time + 5.5f);

            while (KillFeed.Count > 4)
            {
                KillFeed.RemoveAt(0);
                _killFeedExpireTimes.RemoveAt(0);
            }
        }

        public void PlayGunshot(Vector3 muzzlePos, bool isPlayer)
        {
            PlayOneShot(_sfxGun, isPlayer ? 0.45f : 0.22f);
            if (isPlayer) AddCameraShake(0.11f);
            SpawnFlash(muzzlePos, new Color(1f, 0.85f, 0.25f), 0.34f, 0.06f);
        }

        public void PlayMeleeSwing(bool isKick, bool isPlayer)
        {
            PlayOneShot(isKick ? _sfxKick : _sfxPunch, isPlayer ? 0.55f : 0.25f);
            if (isPlayer) AddCameraShake(isKick ? 0.16f : 0.08f);
        }

        public void PlayEquip(bool isPlayer)
        {
            if (isPlayer) PlayOneShot(_sfxEquip, 0.55f);
        }

        public void SpawnImpactSpark(Vector3 pos, bool hitCharacter)
        {
            Color col = hitCharacter ? new Color(1f, 0.28f, 0.2f) : new Color(1f, 0.9f, 0.55f);
            int count = hitCharacter ? 6 : 4;

            for (int i = 0; i < count; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Spark";
                p.transform.position = pos;
                p.transform.localScale = Vector3.one * Random.Range(0.07f, 0.14f);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<Renderer>().sharedMaterial = VisualFactory.CreateColorMaterial(col, 0.9f);

                var spark = p.AddComponent<SimpleSpark>();
                Vector3 v = Random.onUnitSphere * Random.Range(3.5f, 7.5f);
                v.y = Mathf.Abs(v.y) + 1.5f;
                spark.Init(v, 0.24f);
            }
        }

        private void SpawnFlash(Vector3 pos, Color color, float size, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "MuzzleFlash";
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = VisualFactory.CreateColorMaterial(color, 1.8f);
            Destroy(go, duration);
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip, volume);
            }
        }

        private void GenerateProceduralClips()
        {
            _sfxGun = CreateNoiseBurstClip("Gun", 0.11f, 180f, 0.85f);
            _sfxPunch = CreateToneSweepClip("Punch", 0.10f, 220f, 75f, 0.4f);
            _sfxKick = CreateToneSweepClip("Kick", 0.15f, 160f, 45f, 0.55f);
            _sfxEquip = CreateToneSweepClip("Equip", 0.14f, 420f, 840f, 0.05f);
            _sfxHit = CreateToneSweepClip("Hit", 0.07f, 920f, 680f, 0.1f);
            _sfxKill = CreateToneSweepClip("Kill", 0.20f, 660f, 1180f, 0.05f);
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float bassFreq, float noiseMix)
        {
            int sampleRate = 22050;
            int length = Mathf.Max(1, (int)(sampleRate * duration));
            var data = new float[length];
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Pow(1f - (i / (float)length), 2.2f);
                float tone = Mathf.Sin(2f * Mathf.PI * bassFreq * t * (1f - 0.5f * (i / (float)length)));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = (tone * (1f - noiseMix) + noise * noiseMix) * env * 0.75f;
            }

            var clip = AudioClip.Create(name, length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneSweepClip(string name, float duration, float startFreq, float endFreq, float noiseMix)
        {
            int sampleRate = 22050;
            int length = Mathf.Max(1, (int)(sampleRate * duration));
            var data = new float[length];
            var rng = new System.Random(name.GetHashCode() + 17);
            float phase = 0f;

            for (int i = 0; i < length; i++)
            {
                float norm = i / (float)length;
                float freq = Mathf.Lerp(startFreq, endFreq, norm);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Pow(1f - norm, 1.5f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = (Mathf.Sin(phase) * (1f - noiseMix) + noise * noiseMix) * env * 0.65f;
            }

            var clip = AudioClip.Create(name, length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    public class SimpleSpark : MonoBehaviour
    {
        private Vector3 _velocity;
        private float _life;

        public void Init(Vector3 velocity, float life)
        {
            _velocity = velocity;
            _life = life;
        }

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            _velocity.y -= 18f * Time.deltaTime;
            transform.position += _velocity * Time.deltaTime;
            transform.localScale *= 0.94f;
        }
    }
}
