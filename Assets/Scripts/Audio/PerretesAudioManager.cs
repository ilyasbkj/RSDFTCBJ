using System.Collections.Generic;
using Perretes.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perretes.Audio
{
    /// <summary>
    /// Gestor central persistente (DontDestroyOnLoad) de Musica Dinamica y Efectos de Sonido (SFX):
    ///   - Musica de fondo distinta para Menu Principal, Arena Desierto y Coliseo Neon con crossfade suave.
    ///   - Musica adaptativa en combate: acelera tempo/pitch cuando un perro tiene poca vida (< 35% CLUTCH),
    ///     aplica filtro "sonoliento" (Low-Pass) cuando un perro esta DORMIDO y hace duck dramatico en K.O.
    ///   - Banco completo de SFX (ladridos de perro, mordiscos, impactos, lanzamientos, dormir, curar/fumar,
    ///     saltos, doble salto, dash, botones UI, confirmaciones y K.O.) cargados desde Resources/Audio/.
    /// </summary>
    public class PerretesAudioManager : MonoBehaviour
    {
        public static PerretesAudioManager Instance { get; private set; }

        [Header("Mezcla General (Separada por Canales)")]
        [Range(0f, 1f)] public float MusicVolume = 0.50f;
        [Range(0f, 1f)] public float SfxVolume = 0.90f;
        [Range(0f, 1f)] public float MenuMusicVolume = 0.75f;
        [Range(0f, 1f)] public float BattleMusicVolume = 0.75f;
        [Range(0f, 1f)] public float MenuSfxVolume = 0.85f;
        [Range(0f, 1f)] public float DogSfxVolume = 0.90f;
        public bool AdaptiveBattleMusicEnabled = true;
        public float MusicCrossfadeSpeed = 1.8f;

        [Header("Musica Adaptativa en Batalla")]
        [Range(0.1f, 0.6f)] public float LowHealthPinchThreshold = 0.38f;
        [Range(1.0f, 1.25f)] public float PinchMaxPitch = 1.12f;
        public float SleepLowPassCutoff = 920f;

        // Clips de musica cargados desde Resources/Audio/Music/
        private AudioClip musicMenu;
        private AudioClip musicBattleDesert;
        private AudioClip musicBattleNeon;

        // Clips de SFX cargados desde Resources/Audio/SFX/
        private AudioClip sfxUiHover;
        private AudioClip sfxUiClick;
        private AudioClip sfxUiConfirm;
        private AudioClip sfxUiBack;
        private AudioClip sfxUiStartMatch;

        private AudioClip sfxDogBarkBig;
        private AudioClip sfxDogBarkSmall;
        private AudioClip sfxDogGrowl;

        private AudioClip sfxJump;
        private AudioClip sfxDoubleJump;
        private AudioClip sfxLand;
        private AudioClip sfxDash;

        private AudioClip sfxHitLight;
        private AudioClip sfxHitHeavy;
        private AudioClip sfxThrow;
        private AudioClip sfxProjectileHit;
        private AudioClip sfxSleepMagic;
        private AudioClip sfxHealSmoke;
        private AudioClip sfxKO;

        private AudioSource musicSourceA;
        private AudioSource musicSourceB;
        private AudioLowPassFilter lowPassA;
        private AudioLowPassFilter lowPassB;
        private bool usingSourceA = true;
        private float crossfadeT = 1f;

        private AudioSource sfxSource;
        private float currentMusicPitch = 1f;
        private float currentLowPass = 22000f;
        private float koDuckTimer;
        private float fighterScanTimer;
        private readonly List<DogHealthAndStatus> cachedFighters = new List<DogHealthAndStatus>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureInstance();
        }

        public static PerretesAudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<PerretesAudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            var go = new GameObject("PerretesAudioManager");
            Instance = go.AddComponent<PerretesAudioManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            SetupAudioSources();
            LoadAudioLibrary();
            ApplySavedAudioPrefs();

            SceneManager.sceneLoaded += HandleSceneLoaded;
            PlaySceneMusic(SceneManager.GetActiveScene().name, immediate: true);
        }

        public void ApplySavedAudioPrefs()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Volume", 0.85f));
            MenuMusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Vol_MenuMusic", 0.75f));
            BattleMusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Vol_BattleMusic", 0.75f));
            MenuSfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Vol_MenuSfx", 0.85f));
            DogSfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("Perretes_Vol_DogSfx", 0.90f));
            AdaptiveBattleMusicEnabled = PlayerPrefs.GetInt("Perretes_AdaptiveMusic", 1) == 1;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void SetupAudioSources()
        {
            var goA = new GameObject("MusicChannel_A");
            goA.transform.SetParent(transform, false);
            musicSourceA = goA.AddComponent<AudioSource>();
            musicSourceA.loop = true;
            musicSourceA.playOnAwake = false;
            musicSourceA.spatialBlend = 0f;
            lowPassA = goA.AddComponent<AudioLowPassFilter>();
            lowPassA.cutoffFrequency = 22000f;

            var goB = new GameObject("MusicChannel_B");
            goB.transform.SetParent(transform, false);
            musicSourceB = goB.AddComponent<AudioSource>();
            musicSourceB.loop = true;
            musicSourceB.playOnAwake = false;
            musicSourceB.spatialBlend = 0f;
            lowPassB = goB.AddComponent<AudioLowPassFilter>();
            lowPassB.cutoffFrequency = 22000f;

            var goSfx = new GameObject("SFX_OneShotChannel");
            goSfx.transform.SetParent(transform, false);
            sfxSource = goSfx.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        private void LoadAudioLibrary()
        {
            musicMenu = Resources.Load<AudioClip>("Audio/Music/Music_Menu");
            musicBattleDesert = Resources.Load<AudioClip>("Audio/Music/Music_Battle_Desert");
            musicBattleNeon = Resources.Load<AudioClip>("Audio/Music/Music_Battle_Neon");
            if (musicBattleNeon == null) musicBattleNeon = musicBattleDesert;

            sfxUiHover = Resources.Load<AudioClip>("Audio/SFX/SFX_UI_Hover");
            sfxUiClick = Resources.Load<AudioClip>("Audio/SFX/SFX_UI_Click");
            sfxUiConfirm = Resources.Load<AudioClip>("Audio/SFX/SFX_UI_Confirm");
            sfxUiBack = Resources.Load<AudioClip>("Audio/SFX/SFX_UI_Back");
            sfxUiStartMatch = Resources.Load<AudioClip>("Audio/SFX/SFX_UI_StartMatch");

            sfxDogBarkBig = Resources.Load<AudioClip>("Audio/SFX/SFX_Dog_BarkBig");
            sfxDogBarkSmall = Resources.Load<AudioClip>("Audio/SFX/SFX_Dog_BarkSmall");
            sfxDogGrowl = Resources.Load<AudioClip>("Audio/SFX/SFX_Dog_Growl");
            if (sfxDogBarkSmall == null) sfxDogBarkSmall = sfxDogBarkBig;
            if (sfxDogGrowl == null) sfxDogGrowl = sfxDogBarkBig;

            sfxJump = Resources.Load<AudioClip>("Audio/SFX/SFX_Move_Jump");
            sfxDoubleJump = Resources.Load<AudioClip>("Audio/SFX/SFX_Move_DoubleJump");
            sfxLand = Resources.Load<AudioClip>("Audio/SFX/SFX_Move_Land");
            sfxDash = Resources.Load<AudioClip>("Audio/SFX/SFX_Move_Dash");

            sfxHitLight = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_HitLight");
            sfxHitHeavy = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_HitHeavy");
            sfxThrow = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_Throw");
            sfxProjectileHit = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_ProjectileHit");
            sfxSleepMagic = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_SleepMagic");
            sfxHealSmoke = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_HealSmoke");
            sfxKO = Resources.Load<AudioClip>("Audio/SFX/SFX_Combat_KO");
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            cachedFighters.Clear();
            fighterScanTimer = 0f;
            PlaySceneMusic(scene.name, immediate: false);
        }

        public void PlaySceneMusic(string sceneName, bool immediate = false)
        {
            AudioClip target;
            if (sceneName.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0)
                target = musicMenu;
            else if (sceneName.IndexOf("Coliseo", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     sceneName.IndexOf("Neon", System.StringComparison.OrdinalIgnoreCase) >= 0)
                target = musicBattleNeon != null ? musicBattleNeon : musicBattleDesert;
            else
                target = musicBattleDesert != null ? musicBattleDesert : musicMenu;

            if (target == null) return;

            AudioSource active = usingSourceA ? musicSourceA : musicSourceB;
            if (active.clip == target && active.isPlaying) return;

            usingSourceA = !usingSourceA;
            AudioSource next = usingSourceA ? musicSourceA : musicSourceB;
            next.clip = target;
            next.pitch = 1f;
            next.volume = immediate ? MusicVolume : 0f;
            next.Play();

            if (immediate)
            {
                active.Stop();
                active.volume = 0f;
                crossfadeT = 1f;
            }
            else
            {
                crossfadeT = 0f;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            UpdateAdaptiveBattleMusic(dt);

            if (crossfadeT < 1f)
            {
                crossfadeT = Mathf.MoveTowards(crossfadeT, 1f, dt * MusicCrossfadeSpeed);
            }

            string curScene = SceneManager.GetActiveScene().name;
            bool isMenuNow = curScene.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0;
            float channelMusicMult = isMenuNow ? MenuMusicVolume : BattleMusicVolume;

            float dynamicBoost = currentMusicPitch > 1.04f ? 1.14f : 1.0f;
            float duckMult = koDuckTimer > 0f ? 0.55f : 1.0f;
            float targetVol = Mathf.Clamp01(MusicVolume * channelMusicMult * dynamicBoost * duckMult);

            AudioSource active = usingSourceA ? musicSourceA : musicSourceB;
            AudioSource fading = usingSourceA ? musicSourceB : musicSourceA;

            active.volume = targetVol * crossfadeT;
            active.pitch = currentMusicPitch;

            if (fading.isPlaying)
            {
                fading.volume = targetVol * (1f - crossfadeT);
                if (crossfadeT >= 1f) fading.Stop();
            }

            if (lowPassA != null) lowPassA.cutoffFrequency = currentLowPass;
            if (lowPassB != null) lowPassB.cutoffFrequency = currentLowPass;
        }

        private void UpdateAdaptiveBattleMusic(float dt)
        {
            if (koDuckTimer > 0f) koDuckTimer = Mathf.Max(0f, koDuckTimer - dt);

            string sceneName = SceneManager.GetActiveScene().name;
            bool isMenu = sceneName.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0;

            float targetPitch = 1f;
            float targetCutoff = 22000f;

            if (!isMenu && AdaptiveBattleMusicEnabled)
            {
                fighterScanTimer -= dt;
                if (fighterScanTimer <= 0f)
                {
                    fighterScanTimer = 0.4f;
                    cachedFighters.Clear();
                    var found = FindObjectsByType<DogHealthAndStatus>(FindObjectsSortMode.None);
                    for (int i = 0; i < found.Length; i++) cachedFighters.Add(found[i]);
                }

                float lowestHp = 1f;
                bool anySleeping = false;
                bool anyAlive = false;

                for (int i = 0; i < cachedFighters.Count; i++)
                {
                    var f = cachedFighters[i];
                    if (f == null) continue;
                    if (f.ActiveStatus == DogStatusType.Sleep) anySleeping = true;
                    if (!f.IsKO)
                    {
                        anyAlive = true;
                        if (f.HealthNormalized < lowestHp) lowestHp = f.HealthNormalized;
                    }
                }

                if (anyAlive && lowestHp < LowHealthPinchThreshold)
                {
                    // Cuanto mas baja es la vida, mas sube la adrenalina/velocidad de la musica!
                    float urgency = 1f - Mathf.Clamp01(lowestHp / LowHealthPinchThreshold);
                    targetPitch = Mathf.Lerp(1.02f, PinchMaxPitch, urgency);
                }

                if (anySleeping)
                {
                    targetCutoff = SleepLowPassCutoff;
                    targetPitch = Mathf.Min(targetPitch, 0.94f);
                }

                if (koDuckTimer > 0f)
                {
                    targetPitch = 0.88f;
                }
            }

            currentMusicPitch = Mathf.Lerp(currentMusicPitch, targetPitch, dt * 3.5f);
            currentLowPass = Mathf.Lerp(currentLowPass, targetCutoff, dt * 5.0f);
        }

        // =====================================================================
        // REPRODUCCION DE EFECTOS DE SONIDO (UI, MOVIMIENTO Y COMBATE)
        // =====================================================================
        private void PlayOneShotWithPitch(AudioClip clip, float channelMult, float volumeScale = 1f, float pitchMin = 0.96f, float pitchMax = 1.04f)
        {
            if (clip == null || sfxSource == null) return;
            float finalVol = Mathf.Clamp01(SfxVolume * channelMult * volumeScale);
            if (finalVol <= 0.001f) return;
            sfxSource.pitch = Random.Range(pitchMin, pitchMax);
            sfxSource.PlayOneShot(clip, finalVol);
        }

        // --- Canal: Efectos de Sonido de Menus (UI) ---
        public void PlayUiHover() => PlayOneShotWithPitch(sfxUiHover, MenuSfxVolume, 0.42f, 0.98f, 1.06f);
        public void PlayUiClick() => PlayOneShotWithPitch(sfxUiClick, MenuSfxVolume, 0.72f, 0.96f, 1.04f);
        public void PlayUiConfirm() => PlayOneShotWithPitch(sfxUiConfirm, MenuSfxVolume, 0.85f, 0.98f, 1.04f);
        public void PlayUiBack() => PlayOneShotWithPitch(sfxUiBack, MenuSfxVolume, 0.70f, 0.94f, 1.02f);
        public void PlayUiStartMatch() => PlayOneShotWithPitch(sfxUiStartMatch, MenuSfxVolume, 0.95f, 0.98f, 1.02f);

        // --- Canal: Efectos de Sonido de Perros y Combate ---
        public void PlayJump(bool isDoubleJump)
        {
            if (isDoubleJump)
                PlayOneShotWithPitch(sfxDoubleJump != null ? sfxDoubleJump : sfxJump, DogSfxVolume, 0.70f, 1.15f, 1.25f);
            else
                PlayOneShotWithPitch(sfxJump, DogSfxVolume, 0.62f, 0.94f, 1.04f);
        }

        public void PlayLand() => PlayOneShotWithPitch(sfxLand, DogSfxVolume, 0.48f, 0.90f, 1.08f);
        public void PlayDash() => PlayOneShotWithPitch(sfxDash, DogSfxVolume, 0.68f, 0.96f, 1.12f);

        public void PlayDogBark(string fighterName, bool heavy = false)
        {
            bool isSmallDog = !string.IsNullOrEmpty(fighterName) &&
                              (fighterName.IndexOf("dafne", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                               fighterName.IndexOf("chihuahua", System.StringComparison.OrdinalIgnoreCase) >= 0);

            if (isSmallDog)
                PlayOneShotWithPitch(sfxDogBarkSmall, DogSfxVolume, heavy ? 0.95f : 0.78f, 1.08f, 1.24f);
            else
                PlayOneShotWithPitch(sfxDogBarkBig, DogSfxVolume, heavy ? 0.95f : 0.80f, 0.88f, 1.04f);
        }

        public void PlayDogGrowl(string fighterName)
        {
            bool isSmallDog = !string.IsNullOrEmpty(fighterName) &&
                              fighterName.IndexOf("dafne", System.StringComparison.OrdinalIgnoreCase) >= 0;
            PlayOneShotWithPitch(sfxDogGrowl, DogSfxVolume, 0.75f, isSmallDog ? 1.25f : 0.90f, isSmallDog ? 1.40f : 1.05f);
        }

        public void PlayHitImpact(float damage)
        {
            bool heavy = damage >= 14f;
            PlayOneShotWithPitch(heavy ? (sfxHitHeavy != null ? sfxHitHeavy : sfxHitLight) : sfxHitLight, DogSfxVolume, heavy ? 0.95f : 0.75f, 0.90f, 1.10f);
        }

        public void PlayThrowProjectile() => PlayOneShotWithPitch(sfxThrow, DogSfxVolume, 0.82f, 0.95f, 1.15f);
        public void PlayProjectileHit() => PlayOneShotWithPitch(sfxProjectileHit != null ? sfxProjectileHit : sfxHitLight, DogSfxVolume, 0.88f, 0.95f, 1.12f);
        public void PlaySleepMagic() => PlayOneShotWithPitch(sfxSleepMagic, DogSfxVolume, 0.88f, 0.96f, 1.04f);
        public void PlaySmokeHeal() => PlayOneShotWithPitch(sfxHealSmoke, DogSfxVolume, 0.82f, 0.95f, 1.06f);

        public void PlayKO()
        {
            koDuckTimer = 1.15f;
            PlayOneShotWithPitch(sfxKO != null ? sfxKO : sfxHitHeavy, DogSfxVolume, 1.0f, 0.95f, 1.02f);
        }
    }
}
